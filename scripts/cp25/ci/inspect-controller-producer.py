"""Read-only, bounded CP2.5 controller data-flow reconnaissance. No raw image export."""
import bisect
import hashlib
from pathlib import Path, PurePosixPath
import re
import struct
import sys
import zipfile

import capstone
import pefile
from capstone.x86_const import X86_OP_IMM, X86_OP_MEM, X86_REG_RIP

archive = Path(sys.argv[1])
raw = archive.read_bytes()
assert len(raw) == 78560450
assert hashlib.sha1(f"blob {len(raw)}\0".encode() + raw).hexdigest() == "b836bb83deeb36a4a00c2a1145cf6d001737aaca"
with zipfile.ZipFile(archive) as z:
    members = [i for i in z.infolist() if PurePosixPath(i.filename.replace("\\", "/")).name.lower() == "cyberpunk2077.exe"]
    assert len(members) == 1 and members[0].file_size == 66704848
    data = z.read(members[0])
assert hashlib.sha256(data).hexdigest() == "d36e74c47592e9c656ae250078cb40b2be63c782af5bfbeff2280d43e653fab4"
pe = pefile.PE(data=data, fast_load=True)
pe.parse_data_directories(directories=[pefile.DIRECTORY_ENTRY["IMAGE_DIRECTORY_ENTRY_EXCEPTION"], pefile.DIRECTORY_ENTRY["IMAGE_DIRECTORY_ENTRY_IMPORT"]])
functions = sorted((x.struct.BeginAddress, x.struct.EndAddress) for x in pe.DIRECTORY_ENTRY_EXCEPTION)
starts = [x[0] for x in functions]
md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
md.detail = True
def owner(rva):
    i = bisect.bisect_right(starts, rva)-1
    return functions[i] if i >= 0 and functions[i][0] <= rva < functions[i][1] else None
def insns(lo, hi):
    return md.disasm(pe.get_data(lo, hi-lo), lo)
def shape(i):
    # Derived instruction/address/operand metadata only; never export raw bytes.
    return f"{i.address:08x} {i.mnemonic} {i.op_str}"
def report(label, rva, radius=0x70):
    bounds=owner(rva)
    if not bounds:
        print(f"{label} {rva:08x}: no containing unwind function")
        return
    lo,hi=bounds
    print(f"{label}: function {lo:08x}-{hi:08x}; anchor {rva:08x}")
    # Disassemble from the verified function entry, not an arbitrary byte offset.
    if hi-lo>0x10000:
        print("  bounded decode refused for large function")
        return
    instructions=list(insns(lo,hi))
    for i in instructions:
        if abs(i.address-rva)<=radius or (i.mnemonic=="call" and (hi-lo)<0x900):
            print("  "+shape(i))
    calls=[(i.address,i.operands[0].imm) for i in instructions if i.mnemonic=="call" and i.operands and i.operands[0].type==X86_OP_IMM]
    print("  direct calls:", " ".join(f"{a:x}->{b:x}" for a,b in calls[:48]))
print("PASS exact private CP2.5 image; offline analysis only")
# Establish entry/exit semantics, not just individual event sites. Decode exact
# bounded functions, including native failure branches and helper classification.
# Follow the exact concrete and interface SetBool registrations and the
# known menu-key CName. Identify lower-level setters, not the VM thunk.
for label,rva in [("SetBool concrete native thunk",0x10bb09c),("SetBool interface native thunk",0x82ecc4)]:
    b=owner(rva)
    if not b:
        print(label,"leaf",hex(rva))
        for i in insns(rva,rva+0x100):
            print("  "+shape(i))
            if i.mnemonic in ("ret","jmp","int3"):
                break
        continue
    report(label,rva,0x500)
    for i in insns(*b):
        if i.mnemonic in ("call","jmp") and i.operands and i.operands[0].type==X86_OP_IMM:
            target=i.operands[0].imm
            bounds=owner(target)
            if bounds and bounds[1]-bounds[0]<0x600:
                report(f"SetBool thunk {rva:x} direct target",target,0x600)
# Search for native menu-key writer/readers (not all unrelated menu strings).
key=struct.pack("<Q",0xf166a8d28197e541)
for section in pe.sections:
    if not section.Characteristics & 0x20000000:
        continue
    for m in re.finditer(re.escape(key),section.get_data()):
        rva=section.VirtualAddress+m.start()
        b=owner(rva)
        if b:
            report("native IsInMenu key use",rva,0x70)
# Also locate direct callers of the exact key helper, for native menu writes.
target=0x1926684
for section in pe.sections:
    if not section.Characteristics & 0x20000000:
        continue
    for m in re.finditer(rb"\xe8(.{4})",section.get_data(),re.S):
        rva=section.VirtualAddress+m.start()
        if rva+5+struct.unpack("<i",m.group(1))[0]==target:
            report("IsInMenu key helper caller",rva,0x90)
# PS acquisition must prove the whole 0x78-byte packet and validity byte.
report("PS packet acquisition",0x19aa010,0x500)
print("Input API imports:")
for entry in getattr(pe,"DIRECTORY_ENTRY_IMPORT",[]):
    for imp in entry.imports:
        if imp.name and re.search(rb"XInput|HidD_|HidP_|GetRawInput|Gamepad|DirectInput",imp.name,re.I):
            print(f"  {entry.dll.decode(errors='replace')} {imp.name.decode(errors='replace')} IAT={imp.address-pe.OPTIONAL_HEADER.ImageBase:x}")
# Exact named native menu/blackboard candidates; no assumptions about ABI.
names = {}
pattern = re.compile(rb"[A-Za-z_][A-Za-z0-9_:.$]{3,110}\x00")
menu = re.compile(rb"(?:IsInMenu|IsMenuOpen|IsInGame|MenuState|InMenu|MenuSystem|MenuContext|UIContext|IsInPauseMenu|IsPaused|PushGameContext|PopGameContext|ResetGameContext|SwitchMenu|SetMenuState|SetInMenu|OnMenuStateChanged|OnMenuOpened|OnMenuClosed|IsPreGame|SetInGameMenuVisible|InGameMenuVisible|IsInMenu|SetIsInMenu|SetBool|GetBool|UI_System|MenuScenario|OnMenuVisibilityChanged)",re.I)
for section in pe.sections:
    if section.Characteristics & 0x20000000:
        continue
    for m in pattern.finditer(section.get_data()):
        s=m.group()[:-1]
        if menu.search(s) and len(names)<300:
            names[section.VirtualAddress+m.start()]=s.decode("ascii")
print("Named menu candidates:",len(names))
lea = re.compile(rb"[\x48-\x4f]\x8d[\x05\x0d\x15\x1d\x25\x2d\x35\x3d].{4}",re.S)
count=0
for section in pe.sections:
    if not section.Characteristics & 0x20000000:
        continue
    for m in lea.finditer(section.get_data()):
        rva=section.VirtualAddress+m.start()
        target=rva+7+struct.unpack_from("<i",m.group(),3)[0]
        if target not in names:
            continue
        b=owner(rva)
        if b is None:
            continue
        count+=1
        if count<=80:
            print(f"  {names[target]} str={target:x} ref={rva:x} owner={b[0]:x}-{b[1]:x}")
print("Menu xrefs:",count)
print("Evidence only: no backend or menu admission claimed")
