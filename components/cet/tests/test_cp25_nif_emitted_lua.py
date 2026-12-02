from pathlib import Path
import sys
from lupa.luajit21 import LuaRuntime

root=Path(sys.argv[1])
for path in root.glob("*/emitted/**/*.lua"):
    lua=LuaRuntime()
    lua.eval("function(s) local f,e=loadstring(s); assert(f,e) end")(path.read_text(encoding="utf-8-sig"))
for name,modern in [("author-stock",True),("legacy-stock",False)]:
    path=root/name/"emitted/GCET_Semantic/nativeinteractions_engine_worker.lua"
    lua=LuaRuntime()
    worker=lua.execute(path.read_text(encoding="utf-8-sig"))
    check=lua.eval(r'''function(worker, modern)
      local fact, managerCalls, worldCalls, dormantCalls = 0,0,0,0
      local quests={}
      function quests:GetFactStr(name)
        if name=="nif_scene_active" then return fact end
        return 0
      end
      GetPlayer=function()
        return {GetWorldPosition=function() return {x=0,y=0,z=0} end,
                GetWorldForward=function() return {x=0,y=1,z=0} end}
      end
      local mod={quests=quests}
      local manager={hasRealtimeWork=function() return false end,
          update=function() managerCalls=managerCalls+1 end,
          updateDormant=function() dormantCalls=dormantCalls+1 end}
      local world={activeInteractions={},update=function() worldCalls=worldCalls+1 end}
      worker.reset()
      fact=modern and 200 or 1
      worker.update(.016,mod,manager,world,false,function() return quests end)
      assert(managerCalls==1 and dormantCalls==0,"scene manager not realtime")
      assert(worldCalls==(modern and 1 or 0),"author scene-world semantics lost")
      fact=0
      worker.update(.016,mod,manager,world,false,function() return quests end)
      assert(managerCalls==2 and worldCalls==(modern and 2 or 1),"scene exit reconciliation lost")
      return true
    end''')
    assert check(worker,modern)
    print(name+": emitted worker scene selection and exit reconciliation PASS")
