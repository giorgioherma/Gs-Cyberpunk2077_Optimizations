"""Stock CET API migration evidence from private paired RED4 RTTI dumps.

Bounded lexical references and straight-line reflected type candidates. No Lua
execution, whole-program inference, runtime claims, or private symbol publication.
"""
from collections import Counter, defaultdict
from pathlib import Path
import hashlib
import json
import re
import tempfile
import zipfile

DUMPS = {
    "231": ("RTTI dumps 2.31.zip", "ffab360556c32ba5bd570106d0d0c2e254aa9ad72e065c3b7e7a49404d4132dd"),
    "25": ("RTTI dumps 2.5.zip", "9edd3eb75f5e6e3e84c9bff0c7af94df10d1b84c88378ba0be0b98c0be9ac6e9"),
}
DIFF = "RTTI dumps 2.31-to-RTTI dumps 2.5-20261205-135531.zip"
HOOKS = {"Observe", "ObserveBefore", "ObserveAfter", "Override"}

def require(ok, code):
    if not ok:
        raise RuntimeError(code)

def digest(path):
    h = hashlib.sha256()
    with path.open("rb") as stream:
        while chunk := stream.read(1024 * 1024):
            h.update(chunk)
    return h.hexdigest()

def member(z, suffix):
    hits = [i for i in z.infolist() if not i.is_dir() and
            i.filename.replace("\\", "/").endswith(suffix)]
    require(len(hits) == 1, "RTTI_MEMBER_AMBIGUOUS")
    return hits[0]

def names(func):
    full = func["fullName"]
    short = func["shortName"]
    unqualified = full.rsplit("::", 1)[-1]
    return {full, short, unqualified}

def signature(func):
    # Parameter names and native index are not signatures. Flags are retained
    # as a review signal; changed overload sets are not proof of call failure.
    def arg(a):
        return (a.get("type"), a.get("flags", 0))
    return (func["fullName"], func.get("flags", 0),
            tuple(arg(a) for a in func.get("params", [])),
            arg(func.get("return") or {}))

def methods(obj):
    lookup = defaultdict(set)
    for field in ("funcs", "staticFuncs"):
        for func in obj.get(field, []):
            require(isinstance(func.get("fullName"), str) and
                    isinstance(func.get("shortName"), str), "RTTI_FUNCTION_SCHEMA")
            sig = signature(func)
            for name in names(func):
                lookup[name].add(sig)
    return dict(lookup)

class Database:
    def __init__(self, path):
        self.classes = {}
        self.properties = {}
        self.enums = {}
        self.property_schema = True
        self.enum_schema = True
        self.field_counts = Counter()
        self.function_count = 0
        with zipfile.ZipFile(path) as z:
            entries = [i for i in z.infolist() if not i.is_dir() and
                       i.filename.replace("\\", "/").startswith("json/classes/") and
                       i.filename.casefold().endswith(".json")]
            require(len(entries) > 1000, "RTTI_CLASS_COVERAGE")
            require(sum(i.file_size for i in entries) < 512 * 1024 * 1024, "RTTI_CLASS_SIZE")
            for item in entries:
                obj = json.loads(z.read(item))
                self.field_counts.update(obj.keys())
                name = obj.get("name")
                require(isinstance(name, str) and name and name not in self.classes, "RTTI_CLASS_IDENTITY")
                parent = obj.get("parent")
                require(parent is None or isinstance(parent, str), "RTTI_PARENT_SCHEMA")
                self.classes[name] = (parent, methods(obj))
                props = obj.get("props", [])
                if not isinstance(props, list) or not all(
                        isinstance(p, dict) and isinstance(p.get("name"), str)
                        and isinstance(p.get("type"), str) and isinstance(p.get("flags", 0), int)
                        for p in props):
                    self.property_schema = False
                else:
                    index = defaultdict(set)
                    for p in props:
                        index[p["name"]].add(("property", p["type"], p.get("flags", 0)))
                    self.properties[name] = dict(index)
                self.function_count += sum(len(obj.get(f, [])) for f in ("funcs","staticFuncs"))
            glob = json.loads(z.read(member(z, "json/globals.json"))) if not any(
                i.filename == "nativedb/json/globals.json" for i in z.infolist()) else json.loads(z.read("json/globals.json"))
            self.globals = methods(glob)
            self.global_count = len(glob.get("funcs", []))
            enum_entries = [i for i in z.infolist() if not i.is_dir()
                            and i.filename.replace(chr(92), "/").startswith("json/enums/")
                            and i.filename.casefold().endswith(".json")]
            self.enum_schema = bool(enum_entries)
            for item in enum_entries:
                obj = json.loads(z.read(item))
                name, members = obj.get("name"), obj.get("members")
                if not isinstance(name, str) or name in self.enums or not isinstance(members, list) or not all(
                        isinstance(m, dict) and isinstance(m.get("name"), str)
                        and isinstance(m.get("value"), int) for m in members):
                    self.enum_schema = False
                    continue
                self.enums[name] = {m["name"]:{("enum", m["value"])} for m in members}
        require("PlayerPuppet" in self.classes and "IScriptable" in self.classes and
                self.function_count > 10000 and self.global_count > 100, "RTTI_FUNCTION_COVERAGE")
        # If the producer exposes a new function container, refuse rather than
        # report a missing method based on an incomplete index.
        require(not any("func" in k.casefold() and k not in ("funcs","staticFuncs")
                        for k in self.field_counts), "RTTI_UNSUPPORTED_FUNCTION_CONTAINER")

    def class_name(self, name):
        if not isinstance(name, str):
            return None
        if name in self.classes:
            return name
        prefix, sep, base = name.partition(":")
        if sep and prefix in ("handle", "whandle") and base in self.classes:
            return base
        return None

    def lookup(self, kind, owner, name):
        if kind == "type":
            return {("type",)} if self.class_name(owner) else set()
        if kind == "enum":
            return self.enums.get(owner, {}).get(name, set())
        if kind == "game":
            # Game-facing names can resolve to global functions or reflected
            # ScriptGameInstance functions. Compare the same lookup in both
            # game dumps; this is migration evidence, not CET API validation.
            # The exporter may combine static and instance functions, so the
            # class fallback is a reflected-name candidate, not call proof.
            return self.globals.get(name) or self.lookup("hook", "ScriptGameInstance", name)
        if owner not in self.classes:
            return set()
        seen = set()
        result = set()
        while owner and owner not in seen and owner in self.classes:
            seen.add(owner)
            parent, lookup = self.classes[owner]
            if kind == "property":
                result.update(self.properties.get(owner, {}).get(name, ()))
                if result:
                    break
            else:
                result.update(lookup.get(name, ()))
            owner = parent
        return result

    def summary(self):
        return {"classes":len(self.classes),"functions":self.function_count,
                "globalFunctions":self.global_count,"classFields":dict(self.field_counts),
                "propertySchema":self.property_schema,
                "properties":sum(len(p) for p in self.properties.values()),
                "enumSchema":self.enum_schema,"enums":len(self.enums)}

# Tokenizer skips comments and long bracket strings, retains simple literal
# quotes only. Escapes, concatenations and computed arguments stay unresolved.
TOKEN = re.compile(
    r"(?P<longcomment>--\[(?P<ce>=*)\[.*?\](?P=ce)\])"
    r"|(?P<comment>--[^\r\n]*)"
    r"|(?P<longstring>\[(?P<se>=*)\[.*?\](?P=se)\])"
    r"""|(?P<quoted>"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*')"""
    r"|(?P<id>[A-Za-z_][A-Za-z0-9_]*)"
    r"|(?P<space>\s+)|(?P<other>.)", re.DOTALL)

def literal(t):
    if t and t[0] == "quoted" and "\\" not in t[1]:
        return t[1][1:-1]
    return None

def references(src):
    ts = [(m.lastgroup,m.group()) for m in TOKEN.finditer(src)
          if m.lastgroup not in ("longcomment","comment","space")]
    # Named subgroups ce/se may be reported by some regex implementations;
    # normalize according to the containing match.
    def at(i):
        return ts[i] if 0 <= i < len(ts) else ("","")
    def val(i):
        return at(i)[1]
    refs = set()
    dynamic = 0
    for i,(kind,word) in enumerate(ts):
        if kind != "id" or val(i-1) in (".",":","function"):
            continue
        if word in HOOKS and val(i+1) == "(":
            cls,method = literal(at(i+2)),literal(at(i+4))
            if cls and method and val(i+3) == "," and val(i+5) == ",":
                refs.add(("hook",cls,method))
            else:
                dynamic += 1
        elif word == "NewObject" and val(i+1) == "(":
            cls = literal(at(i+2))
            if cls and val(i+3) in (")",","):
                refs.add(("type",cls,""))
            else:
                dynamic += 1
        elif word == "Game" and val(i+1) == "." and at(i+2)[0] == "id" and val(i+3) == "(":
            refs.add(("game","",val(i+2)))
    return refs,dynamic


# Only straight-line single-local bindings and explicit reflected return chains.
# No name-based guesses, interprocedural propagation, or branch merging.
CONTROL = {"function", "if", "then", "elseif", "else", "for", "while", "repeat",
           "until", "do", "end", "return", "break", "goto"}

def typed_references(src, pair):
    lines = defaultdict(list)
    line = 1
    for m in TOKEN.finditer(src):
        if m.lastgroup not in ("longcomment", "comment", "space"):
            lines[line].append((m.lastgroup, m.group()))
        line += m.group().count("\n")
    refs = set()
    bindings = {}
    for ts in lines.values():
        n = len(ts)
        def val(i):
            return ts[i][1] if 0 <= i < n else ""
        def ident(i):
            return 0 <= i < n and ts[i][0] == "id"
        # Parentheses must close on this lexical line for a typed chain.
        stack, ends = [], {}
        for i, t in enumerate(ts):
            if t[1] == "(":
                stack.append(i)
            elif t[1] == ")" and stack:
                ends[stack.pop()] = i + 1
        control = any(k == "id" and v in CONTROL for k,v in ts)
        assignment = any(v == "=" and val(i-1) not in ("=", "~", "<", ">")
                         and val(i+1) != "=" for i,(_,v) in enumerate(ts))
        local = val(0) == "local" and ident(1) and val(2) == "="
        # A nontrivial write can invalidate any tracked binding. A simple local
        # declaration may extend the current straight-line environment.
        if control or (assignment and not local) or val(0) == "local" and not local:
            bindings.clear()
        if local:
            bindings.pop(val(1), None)

        def chain(i):
            start = i
            owner = None
            if val(i) == "Game" and val(i+1) == "." and ident(i+2) and i+3 in ends:
                owner = pair.return_class(("game", "", val(i+2)))
                i = ends[i+3]
            elif val(i) == "NewObject" and i+1 in ends and i+2 < n:
                name = literal(ts[i+2])
                if name and val(i+3) == ")":
                    owner = pair.shared_class(name)
                    i = ends[i+1]
            elif ident(i) and val(i) in bindings:
                owner = bindings[val(i)]
                i += 1
            if i == start:
                return start, None
            while owner and val(i) in (".", ":") and ident(i+1):
                name = val(i+1)
                if i+2 in ends:
                    ref = ("method", owner, name)
                    i = ends[i+2]
                elif val(i) == "." and pair.property_coverage:
                    ref = ("property", owner, name)
                    i += 2
                else:
                    break
                refs.add(ref)
                owner = pair.return_class(ref)
            return i, owner

        for i,(kind,word) in enumerate(ts):
            if kind != "id" or val(i-1) in (".", ":", "function"):
                continue
            if pair.enum_coverage and val(i+1) == "." and ident(i+2) and val(i+3) != "(":
                if word in pair.old.enums or word in pair.new.enums:
                    refs.add(("enum", word, val(i+2)))
            chain(i)
        if local and not control:
            end, owner = chain(3)
            if owner and (end == n or end == n-1 and val(end) == ";"):
                bindings[val(1)] = owner
            else:
                # Not a complete single-expression assignment.
                bindings.clear()
        if control:
            bindings.clear()
    return refs



# This is a declaration index, not a REDscript compiler. Only sources from a
# successful target SCC check are admitted by the caller. Never use an unrelated
# historical source group as a dependency provider.
RED_TOKEN = re.compile(
    r"(?P<comment>//[^\r\n]*|/\*.*?\*/)"
    r"""|(?P<string>"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*')"""
    r"|(?P<id>[A-Za-z_][A-Za-z0-9_]*)|(?P<space>\s+)|(?P<other>.)", re.DOTALL)


# CET .value is the symbolic name (Enum::GetValueName), not the integer.
# EnumInt exposes the number; Enum.new(type, uint32) resolves by number.
# This is a bounded diagnostic, not data-flow or persistence verification.
ENUM_RENUMBERED = "ENUM_VALUE_RENUMBERED"
ENUM_NUMERIC_REVIEW = "ENUM_NUMERIC_CONTEXT_REVIEW"
ENUM_DELTA_STATES = {ENUM_RENUMBERED, ENUM_NUMERIC_REVIEW}


def retained_enum_renumbering(old, new, ref):
    if ref[0] != "enum":
        return False
    a, b = old.lookup(*ref), new.lookup(*ref)
    return (len(a) == len(b) == 1 and a != b and
            all(len(x) == 2 and x[0] == "enum" and isinstance(x[1], int)
                for x in a | b))


def enum_context(src, pair, owners, red=False):
    """Report concrete numeric-context candidates by affected enum type.

    Recognize explicit APIs, literal numeric reconstruction, and simple local
    enum aliases. Unknown conversions are coverage evidence, not proof that
    an unrelated enum changed. Comments and string contents are not code.
    """
    reasons = defaultdict(set)
    unknown = 0
    tokens = []
    line = 1
    for m in (RED_TOKEN if red else TOKEN).finditer(src):
        k, v = m.lastgroup, m.group()
        if k not in ("longcomment", "comment", "space"):
            tokens.append(("quoted" if k == "string" else k, v, line))
        line += v.count("\n")
    n = len(tokens)
    def val(i):
        return tokens[i][1] if 0 <= i < n else ""
    def kind(i):
        return tokens[i][0] if 0 <= i < n else ""
    def quote(i):
        return literal(tokens[i][:2]) if 0 <= i < n else None
    known = set(pair.old.enums) | set(pair.new.enums)

    # Match balanced argument lists without treating nested commas as argument
    # separators. A malformed/unrecognized expression is never a proven name.
    def args(opening):
        if val(opening) != "(":
            return []
        stack = [")"]
        out = []
        start = opening + 1
        closes = {"(": ")", "[": "]", "{": "}"}
        for i in range(start, n):
            v = val(i)
            if v in closes:
                stack.append(closes[v])
            elif v in (")", "]", "}"):
                if not stack or v != stack.pop():
                    return []
                if not stack:
                    out.append((start, i))
                    return out
            elif v == "," and len(stack) == 1:
                out.append((start, i))
                start = i + 1
        return []

    def direct_owner(start, end):
        if (end == start + 3 and val(start) in known
                and val(start+1) == "." and kind(start+2) == "id"):
            return val(start)
        return None

    def constructor(i):
        if val(i) != "Enum" or val(i-1) in (".", ":"):
            return []
        if val(i+1) == "." and val(i+2) == "new":
            return args(i+3)
        return args(i+1)

    def constructor_owner(a):
        if len(a) >= 2 and a[0][1] == a[0][0]+1:
            owner = quote(a[0][0])
            return owner if owner in known else None
        return None

    # A name reused or assigned elsewhere cannot establish even a bounded
    # alias. Aliases are used only to raise review evidence, never for a proof
    # of safety. No interprocedural propagation.
    aliases = {}
    writes = Counter()
    if not red:
        for i in range(n):
            if (kind(i) == "id" and val(i-1) not in (".", ":")
                    and val(i+1) == "=" and val(i+2) != "="):
                writes[val(i)] += 1
            if (val(i) == "local" and kind(i+1) == "id"
                    and val(i+2) == "="):
                start, end = i+3, i+6
                owner = direct_owner(start, end)
                if owner and (end >= n or val(end) == ";" or
                              tokens[end][2] > tokens[end-1][2]):
                    aliases[val(i+1)] = owner
        aliases = {k:v for k,v in aliases.items() if writes[k] == 1}

    def owner_of(span):
        s, e = span
        if e <= s:
            return None
        owner = direct_owner(s,e)
        if owner:
            return owner
        if e == s+1:
            return aliases.get(val(s))
        if not red and val(s) == "Enum":
            return constructor_owner(constructor(s))
        return None

    def mark(owner, reason):
        if owner in owners:
            reasons[owner].add(reason)

    def numeric_literal(span):
        s,e = span
        value = "".join(val(i) for i in range(s,e))
        if not re.fullmatch(r"[+-]?(?:0[xX][0-9a-fA-F]+|[0-9]+)[uUlL]*", value):
            return None
        raw = value.rstrip("uUlL")
        return int(raw, 16 if raw.lstrip("+-").lower().startswith("0x") else 10)

    def reconstruct(owner, span, domain):
        if owner not in owners:
            return
        s,e = span
        if e == s+1 and kind(s) == "quoted":
            # The CET string overload performs lookup by member name.
            if domain == "LUA":
                return
        if (domain == "LUA" and e == s+5
                and direct_owner(s,s+3) and val(s+3) == "." and val(s+4) == "value"):
            return
        number = numeric_literal(span)
        if number is not None:
            def at_value(db):
                return {name for name, values in db.enums.get(owner, {}).items()
                        if ("enum", number) in values}
            if at_value(pair.old) != at_value(pair.new):
                mark(owner, domain+"_CHANGED_NUMERIC_LITERAL")
        else:
            mark(owner, domain+"_NONLITERAL_NUMERIC_OR_NAME_INPUT")

    for i in range(n):
        word = val(i)
        if word in ("EnumInt", "tostring") and val(i-1) not in (".", ":"):
            a = args(i+1)
            if len(a) == 1:
                owner = owner_of(a[0])
                if owner:
                    # tostring(Enum) also includes the numeric representation.
                    mark(owner, ("RED_" if red else "LUA_") +
                         ("ENUM_INT" if word == "EnumInt" else "ENUM_STRING_REPRESENTATION"))
                elif word == "EnumInt":
                    unknown += 1
        if not red and word == "Enum":
            a = constructor(i)
            owner = constructor_owner(a)
            if owner:
                reconstruct(owner, a[1], "LUA")
        if red and word == "IntEnum" and val(i+1) == "<" and val(i+3) == ">":
            a = args(i+4)
            if len(a) == 1:
                reconstruct(val(i+2), a[0], "RED")
        if red and word == "EnumValueToString":
            a = args(i+1)
            if len(a) == 2:
                s,e = a[0]
                if e == s+1:
                    reconstruct(quote(s), a[1], "RED")
    return reasons, unknown


def rtti_result_state(counts, skipped, has_files):
    if (counts.get("OLD_ONLY", 0) or
            counts.get("CHANGED_SIGNATURE_OR_OVERLOAD", 0) or
            counts.get(ENUM_NUMERIC_REVIEW, 0)):
        return "RTTI_MIGRATION_REVIEW"
    if skipped or not has_files:
        return "RTTI_UNRESOLVED"
    return "RTTI_CHECKED_LITERALS_COMPATIBLE"


class Declarations:
    def __init__(self):
        self.aliases = defaultdict(set)
        self.members = defaultdict(set)
        self.extensions = defaultdict(set)

    def add(self, src):
        ts = [(m.lastgroup,m.group()) for m in RED_TOKEN.finditer(src)
              if m.lastgroup not in ("comment","string","space")]
        n = len(ts)
        def val(i):
            return ts[i][1] if 0 <= i < n else ""
        def ident(i):
            return 0 <= i < n and ts[i][0] == "id"
        def qualified(i):
            if not ident(i):
                return "", i
            parts = [val(i)]
            i += 1
            while val(i) == "." and ident(i+1):
                parts.append(val(i+1))
                i += 2
            return ".".join(parts), i
        stack, ends = [], {}
        for i,(_,v) in enumerate(ts):
            if v == "{":
                stack.append(i)
            elif v == "}" and stack:
                ends[stack.pop()] = i
        module = ""
        if val(0) == "module":
            module,_ = qualified(1)
        i = 0
        while i < n:
            if val(i) == "class" and ident(i+1):
                name = val(i+1)
                j = i+2
                if val(j) == "extends":
                    _,j = qualified(j+1)
                if val(j) == "{" and j in ends:
                    full = module+"."+name if module else name
                    self.aliases[full].add(full)
                    self.aliases[name].add(full)
                    k = j+1
                    while k < ends[j]:
                        if val(k) == "func" and ident(k+1) and val(k+2) == "(":
                            self.members[full].add(val(k+1))
                        if k in ends:
                            k = ends[k]+1
                        else:
                            k += 1
                    i = ends[j]+1
                    continue
            if val(i) == "@" and val(i+1) == "addMethod" and val(i+2) == "(":
                target,j = qualified(i+3)
                if target and val(j) == ")":
                    j += 1
                    # Only a bounded sequence of declaration modifiers.
                    while val(j) in ("public","private","protected","static","final",
                                     "native","cb","exec","quest","const"):
                        j += 1
                    if val(j) == "func" and ident(j+1) and val(j+2) == "(":
                        self.extensions[target].add(val(j+1))
            i += 1

    @classmethod
    def from_files(cls, paths):
        result = cls()
        for p in paths:
            try:
                result.add(p.read_text(encoding="utf-8-sig"))
            except UnicodeError:
                # The SCC result is authoritative; unparsed declarations are
                # merely absent from this supplemental index.
                continue
        return result

def declared_reference(ref, indexes):
    kind, owner, name = ref
    if kind == "type":
        prefix, sep, base = owner.partition(":")
        if sep and prefix in ("handle","whandle"):
            owner = base
    elif kind not in ("hook","method") or ";" in name:
        return False
    matches = set().union(*(index.aliases.get(owner, set()) for index in indexes))
    if len(matches) > 1:
        return False
    if kind == "type":
        return bool(matches)
    return any(name in index.extensions.get(owner, ()) or
               any(name in index.members.get(full, ()) or
                   name in index.extensions.get(full, ()) for full in matches)
               for index in indexes)


def check_contract():
    src = """-- Observe('Fake','Ignored',fn)
--[=[ Override('Fake','LongComment',fn) ]=]
local s = "Observe('Fake','String',fn)"
local t = [=[Observe('Fake','LongString',fn)]=]
Observe('Child','Method',fn)
ObserveAfter('Child','Method;Int32',fn)
Override('Child', computed, fn)
NewObject("Child")
NewObject("Child" .. suffix)
Game.Example()
obj.Observe("Fake","Method",fn)
"""
    refs,dynamic = references(src)
    require(refs == {("hook","Child","Method"),("hook","Child","Method;Int32"),
                     ("type","Child",""),("game","","Example")} and dynamic == 2,
            "RTTI_LITERAL_LEXER_CONTRACT")
    # Exercise inherited methods, overload sets, and directional changes
    # without using actual private RTTI or source in the test fixture.
    old = Database.__new__(Database)
    new = Database.__new__(Database)
    old.classes = {"Child":("Parent",{}),"Parent":(None,{"Method":{("old",)}})}
    new.classes = {"Child":("Parent",{}),"Parent":(None,{"Method":{("new",)}})}
    old.classes["ScriptGameInstance"] = (None, {
        "GetExampleSystem":{("same",)}, "RemovedSystem":{("old",)},
        "GlobalWins":{("shadowed-old",)}, "ChangedSystem":{("old",)}})
    new.classes["ScriptGameInstance"] = (None, {
        "GetExampleSystem":{("same",)}, "GlobalWins":{("shadowed-new",)},
        "ChangedSystem":{("new",)}})
    old.globals = {"Gone":{("a",)}, "GlobalWins":{("global",)}}
    new.globals = {"GlobalWins":{("global",)}}
    require(compare(old,new,("game","","GetExampleSystem")) == "UNCHANGED" and
            compare(old,new,("game","","RemovedSystem")) == "OLD_ONLY" and
            compare(old,new,("game","","ChangedSystem")) == "CHANGED_SIGNATURE_OR_OVERLOAD" and
            compare(old,new,("game","","GlobalWins")) == "UNCHANGED" and
            compare(old,new,("game","","Unmapped")) == "NOT_FOUND_IN_EITHER",
            "RTTI_GAME_INSTANCE_LOOKUP_CONTRACT")
    require(compare(old,new,("hook","Child","Method")) == "CHANGED_SIGNATURE_OR_OVERLOAD" and
            compare(old,new,("game","","Gone")) == "OLD_ONLY" and
            compare(old,new,("type","Child","")) == "UNCHANGED" and
            compare(old,new,("hook","Child","Missing")) == "NOT_FOUND_IN_EITHER",
            "RTTI_DIRECTIONAL_CONTRACT")
    # Same reflected type in both versions, inherited member and property,
    # removed enum member, explicit wrapper and reassignment safety.
    sig = ("GetChild", 0, (), ("handle:Child", 0))
    old.globals["GetChild"] = new.globals["GetChild"] = {sig}
    for db in (old,new):
        db.properties = {"Parent":{"value":{("property","Int32",0)}}}
        db.enums = {"ExampleEnum":{"Keep":{("enum",1)}}}
        db.classes["Child"][1]["Keep"] = {("Keep",0,(),("Int32",0))}
    old.enums["ExampleEnum"]["Gone"] = {("enum",2)}
    pair = Pair.__new__(Pair)
    pair.old, pair.new = old,new
    pair.property_coverage = pair.enum_coverage = True
    typed = typed_references("""local c = Game.GetChild()
c:Keep()
local v = c.value
Game.GetChild():Method()
NewObject("handle:Child"):Keep()
local e = ExampleEnum.Gone
c = unknown
c:NotProven()
""", pair)
    require(("method","Child","Keep") in typed and ("method","Child","Method") in typed
            and ("property","Child","value") in typed
            and ("enum","ExampleEnum","Gone") in typed
            and ("method","Child","NotProven") not in typed
            and compare(old,new,("enum","ExampleEnum","Gone")) == "OLD_ONLY"
            and compare(old,new,("type","handle:Child","")) == "UNCHANGED",
            "RTTI_TYPED_MEMBER_CONTRACT")
    provider = Declarations()
    provider.add("""module Example
// class Fake { func Nope() {} }
public class Helper extends IScriptable {
    public func Call() -> Void { let s = "func Fake()"; }
}
@addMethod(PlayerPuppet)
public func Extra() -> Void {}
""")
    other = Declarations()
    other.add("module Other public class Helper { public func OtherCall() -> Void {} }")
    require(declared_reference(("hook","Example.Helper","Call"), (provider,other))
            and declared_reference(("type","handle:Example.Helper",""), (provider,))
            and declared_reference(("hook","PlayerPuppet","Extra"), (provider,))
            and not declared_reference(("hook","Helper","Call"), (provider,other))
            and not declared_reference(("hook","Helper","Call;Int32"), (provider,))
            and not declared_reference(("hook","Helper","Fake"), (provider,))
            and not declared_reference(("type","Fake",""), (provider,)),
            "RTTI_COMPILED_DECLARATION_CONTRACT")
    # Distinguish retained signatures from type/flag changes, but retain
    # the original review verdict for every changed reference.
    exact=("Overload;Int32",0,(("Int32",0),),("Int32",0))
    extra=("Overload;Float",0,(("Float",0),),("Int32",0))
    old.globals["Overload"]={exact}
    new.globals["Overload"]={exact,extra}
    require(delta_reason(old,new,("game","","Overload"))=="ALL_OLD_SIGNATURES_RETAINED"
            and compare(old,new,("game","","Overload"))=="CHANGED_SIGNATURE_OR_OVERLOAD",
            "RTTI_ADDITIVE_EVIDENCE_CONTRACT")
    new.globals["Overload"]={("Overload;Int32",1,(("Int32",0),),("Int32",0))}
    require(delta_reason(old,new,("game","","Overload"))=="SAME_TYPE_SHAPES_FLAGS_CHANGED",
            "RTTI_FLAG_EVIDENCE_CONTRACT")
    new.globals["Overload"]={extra}
    require(delta_reason(old,new,("game","","Overload"))=="NO_OLD_TYPE_SHAPE_RETAINED",
            "RTTI_SIGNATURE_LOSS_EVIDENCE_CONTRACT")
    # Exercise the actual scan verdict, not just individual reference lookup.
    with tempfile.TemporaryDirectory() as temp:
        path = Path(temp)/"migration.lua"
        def scan(source):
            path.write_bytes(source)
            return pair.scan([path])
        mixed = scan(b"Game.GetExampleSystem()\nGame.Unmapped()\nOverride('Child', computed, fn)")
        require(mixed["state"] == "RTTI_CHECKED_LITERALS_COMPATIBLE" and
                mixed["counts"].get("UNCHANGED") == 1 and
                mixed["counts"].get("NOT_FOUND_IN_EITHER") == 1 and
                mixed["dynamicTargets"] == 1,
                "RTTI_MIGRATION_NEUTRAL_REFERENCE_CONTRACT")
        require(scan(b"Game.Unmapped()")["state"] == "RTTI_CHECKED_LITERALS_COMPATIBLE" and
                scan(b"NewObject(computed)")["state"] == "RTTI_CHECKED_LITERALS_COMPATIBLE" and
                scan(b"local x = 1")["state"] == "RTTI_CHECKED_LITERALS_COMPATIBLE",
                "RTTI_MIGRATION_NO_DETECTED_CHANGE_CONTRACT")
        new.globals["Added"] = {("new",)}
        require(scan(b"Game.Added()")["state"] == "RTTI_CHECKED_LITERALS_COMPATIBLE" and
                scan(b"Game.RemovedSystem()\nGame.Unmapped()")["state"] == "RTTI_MIGRATION_REVIEW" and
                scan(b"Game.ChangedSystem()")["state"] == "RTTI_MIGRATION_REVIEW",
                "RTTI_MIGRATION_DIRECTIONAL_VERDICT_CONTRACT")
        # A retained named value is not a signature loss. CET's .value is
        # its name; explicit numeric APIs are independent review evidence.
        old.enums["ExampleEnum"]["Moved"] = {("enum",5)}
        new.enums["ExampleEnum"]["Moved"] = {("enum",7)}
        named = b"local e = ExampleEnum.Moved\nlocal name = e.value"
        direct = scan(named)
        require(direct["state"] == "RTTI_CHECKED_LITERALS_COMPATIBLE" and
                direct["counts"].get(ENUM_RENUMBERED) == 1 and
                direct["findings"][0]["deltaReason"] == "ENUM_VALUE_CHANGED",
                "RTTI_RETAINED_ENUM_NAME_CONTRACT")
        for extra in (b"\nlocal n = EnumInt(e)",
                      b"\nlocal n = EnumInt(ExampleEnum.Moved)",
                      b"\nlocal n = Enum.new('ExampleEnum', 5)",
                      b"\nlocal n = Enum.new('ExampleEnum', savedValue)",
                      b"\nlocal n = tostring(ExampleEnum.Moved)"):
            found = scan(named + extra)
            require(found["state"] == "RTTI_MIGRATION_REVIEW" and
                    found["counts"].get(ENUM_NUMERIC_REVIEW) == 1,
                    "RTTI_ENUM_NUMERIC_CONTEXT_CONTRACT")
        for extra in (b"\nlocal n = Enum.new('ExampleEnum', 'Moved')",
                      b"\nlocal n = Enum.new('ExampleEnum', 1)",
                      b"\nlocal n = Enum.new('ExampleEnum', ExampleEnum.Moved.value)",
                      b"\n-- EnumInt(ExampleEnum.Moved)",
                      b'\nlocal s = "EnumInt(ExampleEnum.Moved)"'):
            require(scan(named + extra)["state"] == "RTTI_CHECKED_LITERALS_COMPATIBLE",
                    "RTTI_ENUM_NAME_OR_UNCHANGED_NUMBER_CONTRACT")
        require(scan(named+b"\nlocal removed = ExampleEnum.Gone")["state"] ==
                "RTTI_MIGRATION_REVIEW" and
                scan(named+b"\nGame.ChangedSystem()")["state"] ==
                "RTTI_MIGRATION_REVIEW", "RTTI_ENUM_INDEPENDENT_BLOCKER_CONTRACT")
        path.write_bytes(named)
        redpath = path.with_suffix(".reds")
        redpath.write_text("let e = IntEnum<ExampleEnum>(5);", encoding="utf-8")
        require(pair.scan([path],red_files=[redpath])["counts"].get(ENUM_NUMERIC_REVIEW)==1,
                "RTTI_ENUM_REDSCRIPT_CONTEXT_CONTRACT")
        require(scan(b"\x1bLua")["state"] == "RTTI_UNRESOLVED" and
                scan(b"\xff")["state"] == "RTTI_UNRESOLVED" and
                pair.scan([])["state"] == "RTTI_UNRESOLVED",
                "RTTI_MIGRATION_UNREADABLE_CONTRACT")

def compare(old,new,ref):
    a,b = old.lookup(*ref),new.lookup(*ref)
    if a and not b: return "OLD_ONLY"
    if b and not a: return "NEW_ONLY"
    if not a and not b: return "NOT_FOUND_IN_EITHER"
    if a == b: return "UNCHANGED"
    return "CHANGED_SIGNATURE_OR_OVERLOAD"

def delta_reason(old,new,ref):
    # Evidence only. Do not equate an additive overload or a flag change
    # with a safe CET call: dispatch/overload resolution is not proven here.
    a,b=old.lookup(*ref),new.lookup(*ref)
    if a and not b:
        return "REMOVED_NAME"
    if not a or not b or a==b:
        return None
    if a < b:
        return "ALL_OLD_SIGNATURES_RETAINED"
    if ref[0] in ("game","hook","method") and all(len(sig)==4 for sig in a|b):
        def shape(sig):
            return (sig[0],tuple(p[0] for p in sig[2]),sig[3][0])
        aa,bb={shape(sig) for sig in a},{shape(sig) for sig in b}
        if aa==bb:
            return "SAME_TYPE_SHAPES_FLAGS_CHANGED"
        if aa<bb:
            return "OLD_TYPE_SHAPES_RETAINED_FLAGS_OR_ADDITIONS"
        if a&b:
            return "SOME_EXACT_SIGNATURES_RETAINED"
        if aa&bb:
            return "SOME_TYPE_SHAPES_RETAINED"
        return "NO_OLD_TYPE_SHAPE_RETAINED"
    if ref[0]=="property":
        if {sig[1] for sig in a}=={sig[1] for sig in b}:
            return "PROPERTY_FLAGS_CHANGED"
        return "PROPERTY_TYPE_CHANGED"
    if ref[0]=="enum":
        return "ENUM_VALUE_CHANGED"
    return "OTHER_SIGNATURE_CHANGE"

class Pair:
    def __init__(self, root):
        check_contract()
        folder = root/"RTTI RESULTS"
        oldpath,newpath = (folder/DUMPS[k][0] for k in ("231","25"))
        require(oldpath.is_file() and newpath.is_file(),"RTTI_PAIR_MISSING")
        for key,path in (("231",oldpath),("25",newpath)):
            require(digest(path) == DUMPS[key][1],"RTTI_ARCHIVE_HASH")
        # The supplied manifest binds the two exact containers. Exporter
        # labels were not independently verified; retain this limitation.
        with zipfile.ZipFile(folder/DIFF) as z:
            manifest = json.loads(z.read(member(z,"/rtti-diff-manifest.json")))
            for key,side in (("231","old"),("25","new")):
                require(manifest["sources"][side]["containerHash"] == DUMPS[key][1] and
                        manifest["sources"][side]["adapterSchemaVersion"] == "red4-rttidumper-json-v1",
                        "RTTI_MANIFEST_IDENTITY")
            self.labels_verified = all(manifest["sources"][s]["labelVerified"] for s in ("old","new"))
        self.old = Database(oldpath)
        self.new = Database(newpath)
        self.property_coverage = self.old.property_schema and self.new.property_schema
        self.enum_coverage = self.old.enum_schema and self.new.enum_schema

    def shared_class(self, name):
        a,b = self.old.class_name(name), self.new.class_name(name)
        return a if a and a == b else None

    def return_class(self, ref):
        a,b = self.old.lookup(*ref), self.new.lookup(*ref)
        if not a or not b:
            return None
        if ref[0] == "property":
            names = {sig[1] for sig in a | b}
        else:
            if any(len(sig) != 4 for sig in a | b):
                return None
            names = {sig[3][0] for sig in a | b}
        return self.shared_class(next(iter(names))) if len(names) == 1 else None

    def summary(self):
        return {"state":"LOADED","old":self.old.summary(),"new":self.new.summary(),
                "oldArchiveSha256":DUMPS["231"][1],"newArchiveSha256":DUMPS["25"][1],
                "exporterVersionLabelsVerified":self.labels_verified,
                "scope":"literal targets and bounded reflected method/property/enum candidates",
                "migrationPolicy":"GAME_VERSION_DELTA_ONLY_V2_ENUM_CONTEXT",
                "propertyCoverage":self.property_coverage,"enumCoverage":self.enum_coverage,
                "runtimeVerified":False}

    def scan(self, files, declarations=(), red_files=()):
        refs = set()
        dynamic = 0
        skipped = 0
        sources = []
        for path in files:
            try:
                raw = path.read_bytes()
                if raw.startswith(b"\x1b"):
                    skipped += 1
                    continue
                src = raw.decode("utf-8-sig")
                found,n = references(src)
                found.update(typed_references(src, self))
            except UnicodeError:
                skipped += 1
                continue
            refs.update(found)
            dynamic += n
            sources.append(src)
        owners = {ref[1] for ref in refs if retained_enum_renumbering(self.old,self.new,ref)}
        numeric = defaultdict(set)
        context = {"scope":"BOUNDED_EXPLICIT_ENUM_NUMERIC_CONTEXT_V1",
                   "luaFilesChecked":0,"redscriptFilesChecked":0,
                   "unattributedLuaEnumIntCalls":0,"unattributedRedscriptEnumIntCalls":0,
                   "unreadableRedscriptFiles":0}
        if owners:
            for src in sources:
                found, unknown = enum_context(src,self,owners)
                context["luaFilesChecked"] += 1
                context["unattributedLuaEnumIntCalls"] += unknown
                for owner, reasons in found.items():
                    numeric[owner].update(reasons)
            for path in red_files:
                try:
                    src = path.read_text(encoding="utf-8-sig")
                except (UnicodeError, OSError):
                    context["unreadableRedscriptFiles"] += 1
                    for owner in owners:
                        numeric[owner].add("REDSCRIPT_CONTEXT_UNREADABLE")
                    continue
                found, unknown = enum_context(src,self,owners,red=True)
                context["redscriptFilesChecked"] += 1
                context["unattributedRedscriptEnumIntCalls"] += unknown
                for owner, reasons in found.items():
                    numeric[owner].update(reasons)
        counts = Counter()
        by_kind = defaultdict(Counter)
        findings = []
        delta_reasons=Counter()
        for ref in sorted(refs):
            state = compare(self.old,self.new,ref)
            if state == "CHANGED_SIGNATURE_OR_OVERLOAD" and retained_enum_renumbering(self.old,self.new,ref):
                state = ENUM_NUMERIC_REVIEW if numeric.get(ref[1]) else ENUM_RENUMBERED
            if state == "NOT_FOUND_IN_EITHER" and declared_reference(ref, declarations):
                state = "COMPILED_REDSCRIPT_DECLARATION_FOUND"
            counts[state] += 1
            by_kind[ref[0]][state] += 1
            if state != "UNCHANGED":
                # No private game symbols or author source in a public artifact.
                finding={"kind":ref[0],"state":state,
                    "referenceId":hashlib.sha256("\0".join(ref).encode()).hexdigest()[:16]}
                reason=delta_reason(self.old,self.new,ref)
                if reason:
                    finding["deltaReason"]=reason
                    delta_reasons[reason]+=1
                if state == ENUM_NUMERIC_REVIEW:
                    finding["numericContextReasons"] = sorted(numeric[ref[1]])
                findings.append(finding)
        # Missing-both and dynamic references remain coverage limitations.
        # A static pass is not proof of complete numeric use or runtime safety.
        result = rtti_result_state(counts, skipped, bool(files))
        return {"state":result,"references":len(refs),"counts":dict(counts),
                "byKind":{k:dict(v) for k,v in by_kind.items()},"dynamicTargets":dynamic,
                "unreadableOrBytecodeFiles":skipped,"findings":findings,"deltaReasons":dict(delta_reasons),
                "enumNumericContext":context,
                "runtimeVerified":False,"allGameCallsCovered":False}
