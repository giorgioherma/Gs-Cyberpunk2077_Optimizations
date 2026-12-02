from pathlib import Path
import sys
from lupa.luajit21 import LuaRuntime

root=Path(sys.argv[1])
files=list(root.glob("*/emitted/**/*.lua"))
assert len(files)>=24,"missing actual emitted source fixtures"
for path in files:
    lua=LuaRuntime()
    lua.eval("function(s) local f,e=loadstring(s); assert(f,e) end")(path.read_text(encoding="utf-8-sig"))
print(f"IFP actual emitted LuaJIT syntax PASS: {len(files)} files; gameplay/activation transitions still require scoped behavioral and live proof")
