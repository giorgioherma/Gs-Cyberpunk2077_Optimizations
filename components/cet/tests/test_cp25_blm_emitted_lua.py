"""Compare actual generated Lua category functions against author originals.
Use LuaJIT, not a game simulation or invented performance evidence.
"""
from pathlib import Path
import sys
from lupa.luajit21 import LuaRuntime

root=Path(sys.argv[1])
def functions(path):
    s=path.read_text(encoding="utf-8-sig")
    lua=LuaRuntime(unpack_returned_tuples=True)
    check=lua.eval("function(s) local f,e=loadstring(s); assert(f,e) end")
    check(s)
    a=s.index("function BetterLootMarkers.GetItemScore")
    b=s.index("function BetterLootMarkers.GetLootCategoryForItem",a)
    return s[a:b]

harness=r'''
BetterLootMarkers={ItemTypes={Qualities={Iconic=99, Common=1, Rare=3, Legendary=5}}}
local calls={}
local errors={}
local function record(kind,item) calls[#calls+1]=kind..":"..item.id end
RPGManager={}
function RPGManager.GetItemDataQuality(item)
    record("quality",item)
    if item.badQuality then error("quality failure") end
    return item.quality
end
function RPGManager.IsItemIconic(item)
    record("iconic",item)
    if item.badIconic then error("iconic failure") end
    return item.iconic
end
Utils={}
function Utils.TryValue(label,fn)
    local ok,value=pcall(fn)
    if not ok then errors[#errors+1]=label;return nil end
    return value
end
function BetterLootMarkers.GetLootCategoryForItem(item)
    record("category",item)
    return item.category
end
'''
cases=r'''
function test(protected)
  calls={};errors={}
  local list={
    {id="1",category="A",quality={value="Rare"},iconic=false},
    {id="2",category="A",quality={value="Common"},iconic=false},
    {id="3",category="A",quality={value="Rare"},iconic=false},
    {id="4",category="A",quality={value="Legendary"},iconic=true},
    {id="5",category="B",iconic=nil},
    {id="6",category="B",quality={value="unknown"},iconic=false},
    {id="7",category="C",quality={value="Common"},iconic=false},
    {id="8",category="C",quality={value="Legendary"},iconic=false}
  }
  if protected then
    list[#list+1]={id="9",category="D",badQuality=true,badIconic=true}
  end
  local result=BetterLootMarkers.ResolveHighestQualityByCategory(list)
  local function value(v)
    if v==nil then return "nil" end
    return tostring(v)
  end
  local rows={}
  for k,v in pairs(result) do
    rows[#rows+1]=k..":"..value(v.count)..":"..value(v.quality and v.quality.value)..":"..value(v.isIconic)
  end
  table.sort(rows)
  return table.concat(rows,";").."|"..table.concat(calls,";").."|"..table.concat(errors,";")
end
'''
for name,protected in [("author-stock",True),("legacy-stock",False),("author-custom",True),("author-partial-gate",True)]:
    outputs=[]
    for phase in ("before","after"):
        code=functions(root/name/(phase+".lua"))
        lua=LuaRuntime(unpack_returned_tuples=True)
        lua.execute(harness+code+cases)
        outputs.append(lua.globals().test(protected))
    assert outputs[0]==outputs[1],(name,"CATEGORY_BEHAVIOR_CHANGED",outputs)
    print(name+": LuaJIT category results, native call ordering and protected fallback equivalent")
for file in root.glob("*/after.lua"):
    functions(file)
print("Actual emitted LuaJIT syntax and scoped behavior checks PASS")
