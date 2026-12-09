"""Run the actual C# emitted current-layout synthetic sources in LuaJIT."""
from pathlib import Path
import sys
from lupa.luajit21 import LuaRuntime

root = Path(sys.argv[1])
lua = LuaRuntime(unpack_returned_tuples=True)
lua.execute("""
events = {}
function ObserveAfter(_, _, callback) events.observer = callback end
function registerForEvent(name, callback) events[name] = callback end
timeTrials = {runtimeData = {inGame=true, inMenu=false}}
tracks = {list={}}
hubs = {setupMappins=function() end}
counts = {spawn=0,race=0,edit=0,cron=0,ui=0,world=0}
spawner = {update=function(dt) counts.spawn=counts.spawn+1 end}
raceLogic = {raceInProgress=false,update=function(dt) counts.race=counts.race+1 end}
te = {active=false,update=function() counts.edit=counts.edit+1 end}
Cron = {Update=function(dt) counts.cron=counts.cron+1 end}
interactionUI = {hubShown=false,update=function() counts.ui=counts.ui+1 end}
world = {update=function() counts.world=counts.world+1 end}
""")
lua.execute((root / "init.lua").read_text(encoding="utf-8-sig"))
lua.execute("""
for i=1,60 do events.onUpdate(0.02) end
assert(counts.spawn==60 and counts.race==60 and counts.edit==60)
assert(counts.cron==60 and counts.ui==60)
assert(counts.world>=10 and counts.world<=13, 'idle world cadence')
local before=counts.world
raceLogic.raceInProgress=true
for i=1,5 do events.onUpdate(0.02) end
assert(counts.world==before+5, 'race is realtime')
raceLogic.raceInProgress=false
te.active=true
before=counts.world
events.onUpdate(0.02)
assert(counts.world==before+1, 'editor is realtime')
te.active=false
interactionUI.hubShown=true
before=counts.world
events.onUpdate(0.02)
assert(counts.world==before+1, 'active hub is realtime')
interactionUI.hubShown=false
timeTrials.runtimeData.inMenu=true
before=counts.world
local spawnBefore=counts.spawn
events.onUpdate(0.02)
assert(counts.world==before and counts.spawn==spawnBefore+1, 'menu lifecycle')
timeTrials.runtimeData.inMenu=false
events.onUpdate(0.02)
assert(counts.world==before+1, 'resume performs immediate scan')
timeTrials.runtimeData.inGame=false
spawnBefore=counts.spawn
events.onUpdate(0.02)
assert(counts.spawn==spawnBefore, 'out of session guard')
timeTrials.runtimeData.inGame=true
before=counts.world
events.onUpdate(0.02)
assert(counts.world==before+1, 'new session immediate scan')
""")
lua.execute("""
gamedataMappinVariant = {UseVariant=1}
calls = {player=0, position=0, tint=0, system=0}
player = {mountedVehicle=false}
Game = {GetPlayer=function() calls.player=calls.player+1; return player end}
TweakDBInterface = {GetUIIconRecord=function() return {} end}
Vector4 = {Distance=function() return 0 end}
function mappinSystem() calls.system=calls.system+1; return nil end
function BuildMapPins(races) end
""")
w = lua.execute((root / "world.lua").read_text(encoding="utf-8-sig"))
lua.globals().testedWorld = w
lua.execute("""
testedWorld.init()
local marker = {
  variant=2,
  GetVariant=function(self) return self.variant end,
  GetWorldPosition=function() calls.position=calls.position+1; return {} end
}
local controller = {
  GetMappin=function() return marker end,
  iconWidget={SetTintColor=function() calls.tint=calls.tint+1 end}
}
events.observer(controller)
assert(calls.player==0, 'empty interactions avoid getter')
testedWorld.interactions[1]={pos={},icon='test',iconColor={}}
events.observer(controller)
assert(calls.position==0 and calls.tint==0, 'foreign variant filtered')
marker.variant=1
events.observer(controller)
assert(calls.position==1 and calls.tint==1, 'owned pin retains tint')
marker.variant=nil
events.observer(controller)
assert(calls.position==2 and calls.tint==2, 'unknown variant falls back')
player.mountedVehicle=true
events.observer(controller)
assert(calls.position==2 and calls.tint==2, 'mounted guard retained')
""")
h = lua.execute((root / "hubs.lua").read_text(encoding="utf-8-sig"))
h.clearMappins()
assert lua.globals().calls.system == 0, "empty registry must not call engine getter"
print("PASS emitted current CyberTrials LuaJIT cadence, lifecycle, observer and registry")
