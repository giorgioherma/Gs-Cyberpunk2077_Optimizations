"""Local CP2.5 deployed-code assessment: existing RTTI engine + native identity.
Read-only game inputs. No Lua execution, DLL loading, or compatibility promotion.
"""
import argparse
from collections import Counter, defaultdict
import hashlib
import importlib
import importlib.util
import json
from pathlib import Path, PureWindowsPath
import stat
import struct
import tempfile

ENGINE_BLOB = 'af2e63bc3a30d794655dcbae4015d4f527f117af'
LUA = 'bin/x64/plugins/cyber_engine_tweaks/mods/'
RED = ('r6/scripts/', 'red4ext/plugins/')


def require(ok, message):
    if not ok:
        raise ValueError(message)


def git_blob(raw):
    return hashlib.sha1(f'blob {len(raw)}\0'.encode() + raw).hexdigest()


def path_for(root, row):
    rel = PureWindowsPath(row['path'])
    require(not rel.anchor and rel.parts and not any(x in ('.', '..') or ':' in x for x in rel.parts), 'invalid relative path')
    p = root
    for part in rel.parts:
        p = p / part
        s = p.lstat()
        require(not stat.S_ISLNK(s.st_mode) and not getattr(s, 'st_file_attributes', 0) & 0x400, 'reparse path')
    return p


def verify(p, row):
    s = p.lstat()
    require(stat.S_ISREG(s.st_mode) and not getattr(s, 'st_file_attributes', 0) & 0x400 and
            [s.st_dev, s.st_ino] == row['identity'] and s.st_size == row['bytes'] and
            s.st_mtime_ns == row['mtime_ns'], 'inventory identity/metadata drift')


class Snapshot:
    def __init__(self, path, raw):
        self.path = path
        self.raw = raw
        self.sha256 = hashlib.sha256(raw).hexdigest()

    def read_bytes(self):
        return self.raw

    def read_text(self, encoding='utf-8-sig'):
        return self.raw.decode(encoding)


def snapshot(root, row):
    p = path_for(root, row)
    verify(p, row)
    raw = p.read_bytes()
    verify(p, row)
    require(len(raw) == row['bytes'], 'short read')
    return Snapshot(row['path'], raw)


def scope(row, suffix):
    p = row['path'].casefold()
    if suffix == '.lua':
        return 'CET_MOD_PATH' if p.startswith(LUA) else 'OTHER_LUA_PATH'
    if suffix == '.reds':
        return 'STANDARD_REDSCRIPT_PATH' if p.startswith(RED[0]) else 'EXTERNAL_PROVIDER_CANDIDATE' if p.startswith(RED[1]) else 'OTHER_REDSCRIPT_PATH'
    return 'NATIVE_FILE'


def collect_sources(root, rows, suffix):
    groups = defaultdict(list)
    errors = []
    for row in rows:
        if Path(row['path']).suffix.lower() != suffix:
            continue
        # All owned files, plus potentially active unowned sources. Other
        # unowned paths do not establish mod ownership or loader relevance.
        kind = scope(row, suffix)
        if not row.get('owner') and kind.startswith('OTHER_'):
            continue
        try:
            groups[row.get('owner')].append((row, snapshot(root, row)))
        except (OSError, ValueError) as e:
            errors.append({'path': row['path'], 'owner': row.get('owner'), 'reason': str(e)})
    return groups, errors


def declarations(engine, groups):
    idx = engine.Declarations()
    unreadable = []
    for entries in groups.values():
        for row, snap in entries:
            if scope(row, '.reds') == 'OTHER_REDSCRIPT_PATH':
                continue
            try:
                idx.add(snap.read_text())
            except UnicodeError:
                unreadable.append(row['path'])
    return idx, unreadable


def ref_id(ref):
    return hashlib.sha256('\0'.join(ref).encode()).hexdigest()[:16]


def scan_owner(engine, pair, entries, own_red, source_decl, target_decl):
    # Retain owner-level enum context. The existing Pair.scan calls the
    # declaration result COMPILED; do not pass merely lexical candidates.
    result = pair.scan([s for _, s in entries], declarations=(), red_files=[s for _, s in own_red])
    finding_ids = {f['referenceId'] for f in result['findings']}
    matches = defaultdict(list)
    ref_by_id = {}
    files = []
    for row, snap in entries:
        f = {'path': row['path'], 'sha256': snap.sha256, 'scope': scope(row, '.lua'), 'finding_ids': []}
        if snap.raw.startswith(b'\x1b'):
            f['read_state'] = 'BYTECODE'
        else:
            try:
                src = snap.read_text()
                f['read_state'] = 'TEXT'
                # Reuse the same lexical functions for exact file attribution,
                # not an independent reference detector.
                if finding_ids:
                    refs, _ = engine.references(src)
                    refs.update(engine.typed_references(src, pair))
                    for ref in sorted(refs):
                        rid = ref_id(ref)
                        if rid in finding_ids:
                            matches[rid].append(row['path'])
                            ref_by_id[rid] = ref
                            f['finding_ids'].append(rid)
            except UnicodeError:
                f['read_state'] = 'UNREADABLE_ENCODING'
        files.append(f)
    for finding in result['findings']:
        rid = finding['referenceId']
        ref = ref_by_id.get(rid)
        finding['files'] = matches[rid]
        if ref is not None:
            finding['reference'] = list(ref)
            if finding['state'] == 'NOT_FOUND_IN_EITHER':
                finding['source_declaration_candidate'] = engine.declared_reference(ref, (source_decl,))
                finding['target_declaration_candidate'] = engine.declared_reference(ref, (target_decl,))
                finding['declaration_scope'] = 'LEXICAL_ONLY_NOT_COMPILED'
    result['files'] = files
    result['verdict'] = 'NOT_ESTABLISHED'
    return result


def pe_header(p):
    with p.open('rb') as f:
        h = f.read(64)
        if len(h) != 64 or h[:2] != b'MZ':
            return {'state': 'NOT_PE'}
        pos = struct.unpack_from('<I', h, 60)[0]
        f.seek(pos)
        h = f.read(26)
    if len(h) != 26 or h[:4] != b'PE\0\0':
        return {'state': 'INVALID_PE_HEADER'}
    machine, sections, stamp, _, _, opt_size, flags = struct.unpack_from('<HHIIIHH', h, 4)
    return {'state': 'PE_HEADER', 'machine': hex(machine), 'sections': sections,
            'timestamp': stamp, 'characteristics': hex(flags),
            'optional_magic': hex(struct.unpack_from('<H', h, 24)[0]) if opt_size >= 2 else None}


def native_file(root, row, pefile):
    p = path_for(root, row)
    verify(p, row)
    digest = hashlib.sha256()
    with p.open('rb') as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b''):
            digest.update(chunk)
    meta = pe_header(p)
    imports = None
    import_state = 'PEFILE_NOT_INSTALLED' if pefile is None else 'NOT_PE'
    if pefile is not None and meta['state'] == 'PE_HEADER':
        try:
            pe = pefile.PE(str(p), fast_load=True)
            try:
                pe.parse_data_directories(directories=[pefile.DIRECTORY_ENTRY['IMAGE_DIRECTORY_ENTRY_IMPORT'], pefile.DIRECTORY_ENTRY['IMAGE_DIRECTORY_ENTRY_DELAY_IMPORT']])
                imports = []
                for field in ('DIRECTORY_ENTRY_IMPORT', 'DIRECTORY_ENTRY_DELAY_IMPORT'):
                    for dll in getattr(pe, field, []):
                        imports.append({'dll': dll.dll.decode('ascii', errors='replace'), 'delay': field.endswith('DELAY_IMPORT'),
                                        'symbols': [i.name.decode('ascii', errors='replace') if i.name else '#'+str(i.ordinal) for i in dll.imports]})
            finally:
                pe.close()
            import_state = 'PARSED'
        except (OSError, ValueError, pefile.PEFormatError) as e:
            import_state = 'PARSE_ERROR: '+str(e)
    verify(p, row)
    return {'path': row['path'], 'owner': row.get('owner'), 'ownership_state': row['state'], 'bytes': row['bytes'],
            'sha256': digest.hexdigest(), 'pe': meta, 'import_state': import_state, 'imports': imports}


def scan_native(roots, inventories):
    try:
        pefile = importlib.import_module('pefile')
    except ImportError:
        pefile = None
    groups = {}
    errors = []
    for env, rows in inventories.items():
        result = []
        for row in rows:
            if Path(row['path']).suffix.lower() not in ('.dll', '.asi'):
                continue
            try:
                result.append(native_file(roots[env], row, pefile))
            except (OSError, ValueError, struct.error) as e:
                errors.append({'env': env, 'path': row['path'], 'owner': row.get('owner'), 'reason': str(e)})
        groups[env] = result
    by_path = {r['path'].casefold(): r for r in groups['CP25']}
    by_hash = defaultdict(list)
    for r in groups['CP25']:
        by_hash[r['sha256']].append(r['path'])
    target_expected = {r['path'].casefold() for r in inventories['CP25'] if Path(r['path']).suffix.lower() in ('.dll', '.asi')}
    for r in groups['CP231']:
        k = r['path'].casefold()
        target = by_path.get(k)
        r['target_same_path'] = ('EXACT_BYTES' if target['sha256'] == r['sha256'] else 'DIFFERENT_BYTES') if target else ('UNREADABLE_TARGET' if k in target_expected else 'NOT_IN_TARGET_INVENTORY')
        r['target_same_sha256_paths'] = by_hash[r['sha256']]
        r['target_same_path_owner'] = target['owner'] if target else None
        r['verdict'] = 'NOT_ESTABLISHED'
    return {'files': groups, 'errors': errors, 'pefile_available': pefile is not None,
            'scope': 'PE metadata, imports where available and binary identity; not ABI/load proof',
            'owned_source_same_path_counts': dict(Counter(r['target_same_path'] for r in groups['CP231'] if r['owner']))}


def find_rtti(engine, work, explicit, searches=()):
    names = [v[0] for v in engine.DUMPS.values()] + [engine.DIFF]
    def complete(root):
        return all((root/'RTTI RESULTS'/n).is_file() for n in names)
    if explicit:
        root = explicit.parent if explicit.name == 'RTTI RESULTS' else explicit
        return root if complete(root) else None
    if complete(work):
        return work
    for base in (work, *searches):
        if base.is_dir():
            for p in base.rglob(names[0]):
                if p.parent.name == 'RTTI RESULTS' and complete(p.parent.parent):
                    return p.parent.parent
    return None


def run_rtti(work, roots, inventories, explicit, searches):
    spec = importlib.util.find_spec('cet_rtti_compatibility')
    require(spec and spec.origin and git_blob(Path(spec.origin).read_bytes()) == ENGINE_BLOB, 'RTTI engine missing or blob mismatch; use pinned source')
    import cet_rtti_compatibility as engine
    root = find_rtti(engine, work, explicit, searches)
    if root is None:
        return {'state': 'RTTI_PAIR_MISSING', 'required': [v[0] for v in engine.DUMPS.values()] + [engine.DIFF]}
    pair = engine.Pair(root)
    lua, lua_errors = collect_sources(roots['CP231'], inventories['CP231'], '.lua')
    sr, sr_errors = collect_sources(roots['CP231'], inventories['CP231'], '.reds')
    tr, tr_errors = collect_sources(roots['CP25'], inventories['CP25'], '.reds')
    sd, su = declarations(engine, sr)
    td, tu = declarations(engine, tr)
    result = []
    owners = sorted(set(lua) | {r['owner'] for r in lua_errors}, key=lambda x: x or '')
    for i, owner in enumerate(owners, 1):
        entries = lua.get(owner, [])
        print(f'RTTI {i}/{len(owners)} {owner or "UNATTRIBUTED"}', flush=True)
        row = scan_owner(engine, pair, entries, sr.get(owner, []), sd, td)
        row['owner'] = owner
        row['input_errors'] = [r for r in lua_errors if r['owner'] == owner]
        if row['input_errors'] and row['state'] != 'RTTI_MIGRATION_REVIEW':
            row['state'] = 'RTTI_UNRESOLVED'
        result.append(row)
    return {'state': 'SCANNED', 'pair': pair.summary(), 'owners': result,
            'owner_states': dict(Counter(r['state'] for r in result if r['owner'])),
            'source_declaration_errors': sr_errors + [{'path':p,'reason':'ENCODING'} for p in su],
            'target_declaration_errors': tr_errors + [{'path':p,'reason':'ENCODING'} for p in tu],
            'scope': 'Owner grouped actual Lua; source/target declaration candidates are lexical, external roots not proven active; no execution or compilation'}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--work', type=Path, required=True)
    p.add_argument('--source-game', type=Path, required=True)
    p.add_argument('--target-game', type=Path, required=True)
    p.add_argument('--rtti-root', type=Path, help='parent directory containing RTTI RESULTS')
    p.add_argument('--rtti-search', type=Path, action='append', default=[], help='additional existing research folder to search')
    a = p.parse_args()
    work = a.work.resolve()
    roots = {'CP231': a.source_game.resolve(), 'CP25': a.target_game.resolve()}
    require(all(work != root and not work.is_relative_to(root) and not root.is_relative_to(work) for root in roots.values()), 'workspace overlaps game')
    invdir = max((x for x in work.glob('inventory-*') if all((x/(e+'.private.json')).is_file() for e in roots)), key=lambda x:x.stat().st_mtime_ns)
    inventories = {}
    inventory_hashes = {}
    for env in roots:
        raw = (invdir/(env+'.private.json')).read_bytes()
        data = json.loads(raw)
        require(data['summary']['metadata_stable'], 'unstable inventory')
        inventories[env] = data['deployed']
        inventory_hashes[env] = hashlib.sha256(raw).hexdigest()
    out = Path(tempfile.mkdtemp(prefix='C1-code-', dir=work))
    print('Native identity scan...', flush=True)
    native = scan_native(roots, inventories)
    (out/'native-summary.json').write_text(json.dumps(native, indent=2), encoding='utf-8')
    try:
        rtti = run_rtti(work, roots, inventories, a.rtti_root, a.rtti_search)
    except (ImportError, OSError, ValueError, RuntimeError) as e:
        rtti = {'state': 'RTTI_BLOCKED', 'reason': str(e)}
    result = {'inventory_sha256': inventory_hashes, 'native': native, 'rtti': rtti}
    path = out/'code-summary.json'
    path.write_text(json.dumps(result, indent=2), encoding='utf-8')
    print('RTTI:', rtti['state'], rtti.get('reason', rtti.get('required', rtti.get('owner_states'))), flush=True)
    print('SEND ME: '+str(path), flush=True)


if __name__ == '__main__':
    main()
