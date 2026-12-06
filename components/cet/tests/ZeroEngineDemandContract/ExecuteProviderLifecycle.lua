local root=arg[1]
local loaded=true
local callback
local reads,named=0,0
local generation=1
local E
local reenter=false
TestPlayer={}
GameSession={
 IsLoaded=function()return loaded end,
 GetState=function()return {isLoaded=loaded} end,
 On=function(fn)callback=fn end
}
local function notify(v)
 loaded=v
 callback({isLoaded=v})
end
CName={new=function(k)return k end}
Game={
 GetCameraSystem=function()
  reads=reads+1
  local value={generation=generation}
  if reenter then
   reenter=false;generation=generation+1;notify(false);notify(true)
  end
  return value
 end,
 GetScriptableSystemsContainer=function()
  return {Get=function(_,key)
   named=named+1
   local value={generation=generation,key=key}
   if reenter then
    reenter=false;generation=generation+1;notify(false);notify(true)
   end
   return value
  end}
 end
}
package.loaded["modules/DerivedState"]={Reset=function()end}
local adapter=arg[2]=="adapter"
E=dofile(root..(adapter and "/provider-session-adapter.lua" or "/provider-session.lua"))
local provider=adapter and assert(E.GCET) or E
assert(reads==0 and named==0,"provider must stay on demand")
assert(provider.GetCameraSystem().generation==1 and provider.GetCameraSystem().generation==1 and reads==1)
assert(provider.GetScriptableSystem("A").generation==1 and provider.GetScriptableSystem("A").generation==1 and named==1)
for i=1,120 do E.Tick()end
assert(reads==1 and named==1,"idle frame must not produce values")
generation=2;notify(false);notify(true)
assert(reads==1 and named==1,"session events only invalidate")
assert(provider.GetCameraSystem().generation==2 and reads==2)
assert(provider.GetScriptableSystem("A").generation==2 and named==2,"same player, new session")
generation=3;loaded=false;E.Tick();loaded=true;E.Tick()
assert(provider.GetCameraSystem().generation==3 and reads==3,"existing live session resync")
generation=4;E.Invalidate()
assert(provider.GetCameraSystem().generation==4 and reads==4,"original invalidation callback")
E.Invalidate();reenter=true
assert(provider.GetCameraSystem().generation==4 and reads==5,"do not replay in-flight original call")
assert(provider.GetCameraSystem().generation==5 and reads==6,"old result must not fill new session")
E.Invalidate();reenter=true
assert(provider.GetScriptableSystem("A").generation==5)
assert(provider.GetScriptableSystem("A").generation==6 and named==4,"named result must not fill new session")
-- Main menu: the engine can reload scripts without another player/session
-- event. Keep the actual caller getter live even when both epoch and session
-- flag are unchanged, and do not repopulate the cache with pregame objects.
notify(false)
TestPlayer=nil
local menuReads,menuNamed=reads,named
generation=7
assert(provider.GetCameraSystem().generation==7)
assert(provider.GetScriptableSystem("A").generation==7)
generation=8 -- simulated replacement; no notification, still same nil epoch
assert(provider.GetCameraSystem().generation==8 and reads==menuReads+2)
assert(provider.GetScriptableSystem("A").generation==8 and named==menuNamed+2)
-- A retained player during a known unloaded state is not cache authority.
TestPlayer={}
generation=9
assert(provider.GetCameraSystem().generation==9)
generation=10
assert(provider.GetCameraSystem().generation==10)
assert(provider.GetScriptableSystem("A").generation==10)
generation=11
assert(provider.GetScriptableSystem("A").generation==11)
-- A loaded flag without a valid player is also insufficient.
notify(true)
TestPlayer=nil
generation=12
assert(provider.GetCameraSystem().generation==12)
generation=13
assert(provider.GetCameraSystem().generation==13)
assert(provider.GetScriptableSystem("A").generation==13)
generation=14
assert(provider.GetScriptableSystem("A").generation==14)
-- Normal attached gameplay still uses the shared cache.
TestPlayer={}
local attachedReads,attachedNamed=reads,named
generation=15
assert(provider.GetCameraSystem().generation==15 and provider.GetCameraSystem().generation==15 and reads==attachedReads+1)
assert(provider.GetScriptableSystem("A").generation==15 and provider.GetScriptableSystem("A").generation==15 and named==attachedNamed+1)
print("Shared provider lifetime ("..(adapter and "adapter" or "root").."): menu live reads, attached cache, unchanged session reload model, reentrant fills and named provider PASS")
