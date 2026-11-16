using AdimiDuel_Server.Duel;
using AdimiToolsShared;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using NetworkMessages.FromServer;

static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
static (MissionPeer,Agent) AddPlayer(Mission mission,string name,float x,float y,int index)
{
 var peer=new MissionPeer{Name=name}; var agent=new Agent{MissionPeer=peer,Position=new Vec3(x,y,0),Index=index};
 peer.ControlledAgent=agent;peer.Network.Peer=peer;mission.AllAgents.Add(agent);GameNetwork.NetworkPeers.Add(peer.Network);return(peer,agent);
}
static (GameEntity,SynchedMissionObject) AddSynched(Scene scene,string name,MatrixFrame frame,params string[] tags)
{
 var entity=new GameEntity(name,frame,tags);var sync=new SynchedMissionObject();entity.AddScript(sync);scene.Entities.Add(entity);return(entity,sync);
}
static void Hit(AdimiToolsArcheryBehavior behavior,Agent attacker,GameEntity entity,WeaponClass kind,bool missile,int missileIndex=-1)
{
 var collision=new AttackCollisionData{IsMissile=missile,AffectorWeaponSlotOrMissileIndex=missileIndex};
 var weapon=new MissionWeapon{CurrentUsageItem=new WeaponComponentData{WeaponClass=kind}};
 behavior.OnRegisterBlow(attacker,null!,new WeakGameEntity(entity),new Blow(),ref collision,in weapon);
}
static float Length(Vec3 v)=>MathF.Sqrt(v.x*v.x+v.y*v.y+v.z*v.z);
static bool Close(float a,float b)=>Math.Abs(a-b)<0.001f;
static float Dot(Vec3 a,Vec3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
var mission=new Mission(); var behavior=new AdimiToolsArcheryBehavior(); mission.Add(behavior);
var scoreSync=new AdimiToolsArcheryScoreSync();mission.Add(scoreSync);
var duelMode=new AdimiToolsMissionMultiplayerDuel();mission.Add(duelMode);mission.Add(new AdimiToolsTeamBattleBehavior());mission.Add(new AdimiToolsAiArenaBehavior());
var area=new GameEntity("area",MatrixFrame.At(0,0),"adimi_archery_area");
area.AddScript(new VolumeBox{MinX=-20,MaxX=20,MinY=-20,MaxY=20});mission.Scene.Entities.Add(area);
var lane1=new GameEntity("lane1",MatrixFrame.At(-10,-8),"adimi_archery_lane");
lane1.AddScript(new VolumeBox{MinX=-11,MaxX=-9,MinY=-9,MaxY=-7});mission.Scene.Entities.Add(lane1);
var lane2=new GameEntity("lane2",MatrixFrame.At(-10,-4),"adimi_archery_lane");
lane2.AddScript(new VolumeBox{MinX=-11,MaxX=-9,MinY=-5,MaxY=-3});mission.Scene.Entities.Add(lane2);
mission.Scene.Paths["adimi_archery_path_1"]=new TaleWorlds.Engine.Path();
var (pot1,sync1)=AddSynched(mission.Scene,"pot1",MatrixFrame.At(0,0),"adimi_archery_target","adimi_archery_id_1");
var (pot2,sync2)=AddSynched(mission.Scene,"pot2",MatrixFrame.At(2,1.17557f),"adimi_archery_target","adimi_archery_id_2","adimi_archery_path_1","adimi_archery_speed_3","adimi_archery_hits_3","adimi_archery_score_2");
var (broken1,shards1)=AddSynched(mission.Scene,"broken1",MatrixFrame.At(0,1),"adimi_archery_broken","adimi_archery_id_1");
var (broken2,shards2)=AddSynched(mission.Scene,"broken2",MatrixFrame.At(2,1),"adimi_archery_broken","adimi_archery_id_2");
var (staticPot,staticSync)=AddSynched(mission.Scene,"staticPot",MatrixFrame.At(5,-2),"adimi_archery_target","adimi_archery_id_13","adimi_archery_static","adimi_archery_hits_2","adimi_archery_score_3");
var (staticBroken,staticShards)=AddSynched(mission.Scene,"staticBroken",MatrixFrame.At(5,-2),"adimi_archery_broken","adimi_archery_id_13");
var extraPots=new List<GameEntity>();
for(int id=3;id<=12;id++)
{
 float x=(id-2)%10;float y=2*MathF.Sin(MathF.PI*x/10);
 var (pot,_)=AddSynched(mission.Scene,$"pot{id}",MatrixFrame.At(x,y),"adimi_archery_target",$"adimi_archery_id_{id}","adimi_archery_path_1");
 AddSynched(mission.Scene,$"broken{id}",MatrixFrame.At(x,y),"adimi_archery_broken",$"adimi_archery_id_{id}");
 extraPots.Add(pot);
}
mission.Scene.Entities.Add(new GameEntity("start",MatrixFrame.At(-10,-8),"adimi_archery_start"));
mission.Scene.Entities.Add(new GameEntity("reset",MatrixFrame.At(-10,-7),"adimi_archery_reset"));
mission.Scene.Entities.Add(new GameEntity("spawn",MatrixFrame.At(80,0),"spawnpoint"));
var scoreSlots=new Dictionary<(int player,int place,int value),SynchedMissionObject>();
for(int player=0;player<2;player++)
{
 for(int place=0;place<2;place++)
 {
  for(int value=0;value<10;value++)
  {
   var (entity,sync)=AddSynched(mission.Scene,$"digit_{player}_{place}_{value}",MatrixFrame.At(0,0,-100),
    "adimi_archery_digit",$"adimi_archery_slot_{player}",$"adimi_archery_place_{place}",$"adimi_archery_value_{value}");
   entity.SceneVisible=false;scoreSlots.Add((player,place,value),sync);
  }
 }
}
var (alice,a)=AddPlayer(mission,"Alice",-10,-8,1);
var (bob,b)=AddPlayer(mission,"Bob",-10,-4,2);
var (bystander,c)=AddPlayer(mission,"Bystander",-10,-8,3);
scoreSync.AfterStart();behavior.AfterStart();
Check(behavior.IsPositionInArena(new Vec3(0,0,0)) && !behavior.IsPositionInActiveArena(new Vec3(0,0,0)),
 "configured archery Box must be detectable before a contest starts");
Check(AdimiToolsConsoleLog.Logs.Any(x=>x.Contains("competition ready")),string.Join(" | ",AdimiToolsConsoleLog.Logs));
Check(scoreSync.HasCapacity(2,13)&&!scoreSync.HasCapacity(2,100)&&!scoreSync.HasCapacity(2,1000),
 "digit capacity validation failed");
Check(sync1.Flags.HasFlag(BodyFlags.Moveable)&&!shards1.Visible,"initial setup");
behavior.OnControlHit(a,true);
Check(!behavior.IsPeerReserved(alice) && AdimiToolsNotifier.Messages.Any(x=>x.Item2.Contains("只能站一名")),"duplicate lane must reject start");
c.Position=new Vec3(-5,8,0);
mission.CurrentTime=1;
Hit(behavior,a,pot1,WeaponClass.OneHanded,false);
Check(!sync1.Visible && sync1.Flags.HasFlag(BodyFlags.Disabled) && shards1.Visible && shards1.Bursts==1,"practice break");
Hit(behavior,a,pot2,WeaponClass.Arrow,true,100);
Hit(behavior,a,staticPot,WeaponClass.Arrow,true,101);
Check(sync2.Visible&&staticSync.Visible,"practice targets broke before reaching their hit counts");
Hit(behavior,a,staticPot,WeaponClass.Arrow,true,102);
Check(!staticSync.Visible && staticSync.Flags.HasFlag(BodyFlags.Disabled) && staticShards.Visible,"fixed practice target did not break");
behavior.OnControlHit(a,false);
Check(sync1.Visible && !sync1.Flags.HasFlag(BodyFlags.Disabled) && !shards1.Visible,"manual practice reset");
Check(staticSync.Visible && !staticSync.Flags.HasFlag(BodyFlags.Disabled) && !staticShards.Visible,"manual reset did not restore fixed target");
behavior.OnControlHit(a,true);
Check(behavior.IsPeerReserved(alice)&&behavior.IsPeerReserved(bob),"roster must be locked at start");
Check(c.Position.x==80,"bystander was not moved outside");
Check(!behavior.IsPeerReserved(bystander),"outsider became participant");
GameNetwork.Directed.Clear();scoreSync.OnMissionTick(.1f);
foreach(var viewer in new[]{alice.Network,bob.Network,bystander.Network})
{
 Check(GameNetwork.Directed.Count(x=>x.receiver==viewer && x.msg is SetMissionObjectVisibility visible && visible.Visible)==2,
  "each connected viewer must see both initial scores");
}
var aliceView=GameNetwork.Directed.Where(x=>x.receiver==alice.Network).Select(x=>x.msg)
 .OfType<SetMissionObjectFrame>().Single(x=>x.Id==scoreSlots[(0,0,0)].Id);
var bobView=GameNetwork.Directed.Where(x=>x.receiver==bob.Network).Select(x=>x.msg)
 .OfType<SetMissionObjectFrame>().Single(x=>x.Id==scoreSlots[(0,0,0)].Id);
Check(aliceView.Frame.rotation.u.y<0&&bobView.Frame.rotation.u.y>0,"digits must face each viewer");
mission.CurrentTime=3;behavior.OnMissionTick(.1f);
Check(Math.Abs(pot1.GlobalPosition.x-4)<0.01f && pot1.GlobalPosition.y>1.8f,"server pot did not follow the curved path");
Check(Math.Abs(pot2.GlobalPosition.x-8)<0.3f,"per-pot speed or path offset is wrong");
Check(staticPot.GlobalPosition.x==5 && staticPot.GlobalPosition.y==-2,"fixed target moved from its editor position");
Check(GameNetwork.Messages.Where(x=>x.msg is SetMissionObjectFrameOverTime).All(x=>x.flags==GameNetwork.EventBroadcastFlags.None),"motion polluted mission record");
Check(!GameNetwork.Messages.Any(x=>x.msg is SetMissionObjectFrameOverTime move && move.Id==staticSync.Id),"fixed target received a movement broadcast");
GameNetwork.Directed.Clear();behavior.SynchronizeTargets(bystander.Network);
Check(GameNetwork.Directed.Any(x=>x.receiver==bystander.Network && x.msg is SetMissionObjectFrame frame && frame.Id==staticSync.Id),"late join missed fixed target position");
Check(!GameNetwork.Directed.Any(x=>x.receiver==bystander.Network && x.msg is SetMissionObjectFrameOverTime move && move.Id==staticSync.Id),"late join received a fixed target movement");
Hit(behavior,c,pot1,WeaponClass.Arrow,true);
Check(sync1.Visible,"outsider broke a contest pot");
Hit(behavior,a,pot1,WeaponClass.OneHanded,false);
Check(sync1.Visible,"melee broke a contest pot");
Hit(behavior,a,pot1,WeaponClass.Arrow,true);
Check(!sync1.Visible && shards1.Visible,"Alice's arrow did not break pot");
Hit(behavior,b,pot1,WeaponClass.Arrow,true);
Hit(behavior,c,pot2,WeaponClass.Arrow,true,200);
Hit(behavior,a,pot2,WeaponClass.OneHanded,false);
Hit(behavior,a,pot2,WeaponClass.Arrow,true,201);
Hit(behavior,a,pot2,WeaponClass.Arrow,true,201);
Hit(behavior,b,pot2,WeaponClass.Arrow,true,202);
Check(sync2.Visible&&!shards2.Visible&&behavior.GetVisibleScores()[1].Value==0,
 "partial hits, duplicate callbacks, outsiders or melee broke or scored the moving pot");
Hit(behavior,b,pot2,WeaponClass.Arrow,true,203);
Check(!sync2.Visible&&shards2.Visible,"Bob's arrow did not break pot");
Check(behavior.GetVisibleScores()[0].Value==1&&behavior.GetVisibleScores()[1].Value==2,
 "the final shooter did not receive the moving target's configured points");
Hit(behavior,b,staticPot,WeaponClass.Arrow,true,204);
Check(staticSync.Visible,"fixed target broke before its second hit");
Hit(behavior,b,staticPot,WeaponClass.Arrow,true,205);
Check(!staticSync.Visible && staticShards.Visible,"Bob's arrow did not break fixed target");
foreach(GameEntity extra in extraPots.Take(9))Hit(behavior,a,extra,WeaponClass.Arrow,true);
GameNetwork.Directed.Clear();scoreSync.OnMissionTick(.1f);
foreach(var viewer in new[]{alice.Network,bob.Network,bystander.Network})
{
 Check(GameNetwork.Directed.Any(x=>x.receiver==viewer && x.msg is SetMissionObjectVisibility visible
   && visible.Visible && visible.Id==scoreSlots[(0,1,1)].Id),"Alice's tens digit was not updated for every viewer");
 Check(GameNetwork.Directed.Any(x=>x.receiver==viewer && x.msg is SetMissionObjectVisibility visible
   && visible.Visible && visible.Id==scoreSlots[(1,0,5)].Id),"Bob's score was not updated for every viewer");
}
GameNetwork.Directed.Clear();scoreSync.ResetObserver(bystander);scoreSync.OnMissionTick(.1f);
Check(GameNetwork.Directed.Count(x=>x.receiver==bystander.Network && x.msg is SetMissionObjectVisibility visible && visible.Visible)==3,
 "a reconnecting observer did not receive every visible digit");
behavior.OnControlHit(a,false);
Check(!sync1.Visible&&AdimiToolsNotifier.Messages.Any(x=>x.Item2.Contains("比赛正在进行")),"active contest allowed reset");
c.Position=new Vec3(-5,8,0); mission.CurrentTime=4.2; behavior.OnMissionTick(.1f); Check(c.Position.x==80,"intruder was not cleared during contest");
behavior.SynchronizeTargets(bystander.Network);
Check(GameNetwork.Messages.Any(x=>x.msg is AddMissionObjectBodyFlags),"late join missed body state");
mission.CurrentTime=121;behavior.OnMissionTick(.1f);
Check(!behavior.IsPeerReserved(alice)&&!behavior.IsPeerReserved(bob),"contest did not end on time");
Check(sync1.Visible&&sync2.Visible&&!shards1.Visible&&!shards2.Visible,"end did not restore all pots");
Check(staticSync.Visible&&!staticShards.Visible&&staticPot.GlobalPosition.x==5&&staticPot.GlobalPosition.y==-2,"end did not restore fixed target at its editor position");
Check(behavior.GetVisibleScores().Length==2&&behavior.GetVisibleScores()[0].Value==10&&behavior.GetVisibleScores()[1].Value==5,"final scores or duplicate scoring are wrong");
Check(!AdimiToolsNotifier.Messages.Any(x=>x.Item2.StartsWith("1. Alice")),"contest should not send a ranking");
Check(AdimiToolsNotifier.Messages.Any(x=>x.Item2.Contains("比赛结束")),"end notice missing");
mission.CurrentTime=124;behavior.OnMissionTick(.1f);
Check(Math.Abs(pot1.GlobalPosition.x-6)<0.01f,"restored target did not resume on its path");
mission.CurrentTime=128;behavior.OnMissionTick(.1f);
Check(Math.Abs(pot1.GlobalPosition.x-6)<0.01f,"target did not reverse on the path");
Check(behavior.IsPositionInActiveArena(new Vec3(0,0,0))==false,"finished contest still owns area");
mission.CurrentTime=131.1;GameNetwork.Directed.Clear();scoreSync.OnMissionTick(.1f);
Check(behavior.GetVisibleScores().Length==0&&GameNetwork.Directed.Any(x=>x.msg is SetMissionObjectVisibility visible&&!visible.Visible),
 "final scores should disappear after ten seconds");
mission.CurrentTime=132;behavior.OnControlHit(a,true);
Check(behavior.IsPeerReserved(alice),"second contest failed to start");
Hit(behavior,a,pot1,WeaponClass.Arrow,true);
duelMode.Busy.Add(bystander);c.Position=new Vec3(-5,8,0);
mission.CurrentTime=133.1;behavior.OnMissionTick(.1f);
Check(!behavior.IsPeerReserved(alice)&&sync1.Visible&&!shards1.Visible,"a conflicting match must cancel and restore targets");
Check(c.Position.x==-5,"a player in another match must not be teleported");
duelMode.Busy.Clear();c.Position=new Vec3(80,0,0);mission.CurrentTime=135;behavior.OnControlHit(a,true);
Hit(behavior,a,pot1,WeaponClass.Arrow,true);
Check(!sync1.Visible,"target should be broken before live behavior removal");
behavior.OnRemoveBehavior();
Check(!behavior.IsPeerReserved(alice)&&sync1.Visible&&!shards1.Visible,"live behavior removal did not restore targets");
scoreSync.OnRemoveBehavior();
staticPot.Tags.Add("adimi_archery_path_1");
var invalidStatic=new AdimiToolsArcheryBehavior{Mission=mission};
invalidStatic.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("static and cannot have a path"),"static target with a path must be rejected");
staticPot.Tags.Remove("adimi_archery_path_1");
staticPot.Tags.Add("adimi_archery_speed_3");
invalidStatic.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("static and cannot have a path"),"static target with a speed must be rejected");
staticPot.Tags.Remove("adimi_archery_speed_3");
pot2.Tags.Add("adimi_archery_hits_2");
new AdimiToolsArcheryBehavior{Mission=mission}.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("adimi_archery_hits_"),"duplicate hit count tags must be rejected");
pot2.Tags.Remove("adimi_archery_hits_2");
pot2.Tags.Remove("adimi_archery_score_2");
pot2.Tags.Add("adimi_archery_score_4");
new AdimiToolsArcheryBehavior{Mission=mission}.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("adimi_archery_score_"),"out-of-range score tags must be rejected");
pot2.Tags.Remove("adimi_archery_score_4");
pot2.Tags.Add("adimi_archery_score_2");
pot1.Tags.Add("adimi_archery_hits_03");
new AdimiToolsArcheryBehavior{Mission=mission}.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("adimi_archery_hits_"),"noncanonical hit tags must be rejected");
pot1.Tags.Remove("adimi_archery_hits_03");
pot1.AddScript(new DestructableComponent());
var invalid=new AdimiToolsArcheryBehavior{Mission=mission};
invalid.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("competition disabled"),"native destruction component should be rejected");
Console.WriteLine("PASS: mocked contest with fixed and moving targets, scoring, late join, timeout and restore.");

// Four 3-point targets need two-digit score slots even though there are fewer than ten targets.
var capacityMission=new Mission();var capacityBehavior=new AdimiToolsArcheryBehavior();capacityMission.Add(capacityBehavior);
var capacityScores=new AdimiToolsArcheryScoreSync();capacityMission.Add(capacityScores);
var capacityArea=new GameEntity("area",MatrixFrame.At(0,0),"adimi_archery_area");
capacityArea.AddScript(new VolumeBox{MinX=-20,MaxX=20,MinY=-20,MaxY=20});capacityMission.Scene.Entities.Add(capacityArea);
var capacityLane=new GameEntity("lane",MatrixFrame.At(-10,-8),"adimi_archery_lane");
capacityLane.AddScript(new VolumeBox{MinX=-11,MaxX=-9,MinY=-9,MaxY=-7});capacityMission.Scene.Entities.Add(capacityLane);
capacityMission.Scene.Entities.Add(new GameEntity("start",MatrixFrame.At(-10,-8),"adimi_archery_start"));
capacityMission.Scene.Entities.Add(new GameEntity("reset",MatrixFrame.At(-10,-7),"adimi_archery_reset"));
for(int id=1;id<=4;id++)
{
 AddSynched(capacityMission.Scene,$"weighted{id}",MatrixFrame.At(id,0),"adimi_archery_target",$"adimi_archery_id_{id}","adimi_archery_static","adimi_archery_score_3");
 AddSynched(capacityMission.Scene,$"weightedBroken{id}",MatrixFrame.At(id,0),"adimi_archery_broken",$"adimi_archery_id_{id}");
}
for(int digit=0;digit<10;digit++)
{
 var (entity,_)=AddSynched(capacityMission.Scene,$"slot{digit}",MatrixFrame.At(0,0,-100),"adimi_archery_digit","adimi_archery_slot_0","adimi_archery_place_0",$"adimi_archery_value_{digit}");
 entity.SceneVisible=false;
}
capacityScores.AfterStart();capacityBehavior.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("maximum score 12"),"digit capacity must account for configured target scores");

// The current deliverable is a standalone mechanism, with no archery setup.
var mechanismMission=new Mission();var mechanism=new AdimiToolsMechanismBehavior();mechanismMission.Add(mechanism);
var armStart=MatrixFrame.At(195.72f,143.97f,15.42f);
var armAngles=new Vec3(-64.57f*MathF.PI/180f,-MathF.PI,-MathF.PI);
armStart.rotation.ApplyEulerAngles(in armAngles);
armStart.rotation.s=armStart.rotation.s*1.9f;armStart.rotation.f=armStart.rotation.f*2.751f;armStart.rotation.u=armStart.rotation.u*1.513f;
var (arm,armSync)=AddSynched(mechanismMission.Scene,"arm",armStart,"adimi_mechanism_arm");
var carrierStart=MatrixFrame.At(194.21f,157.23f,9.17f);
var fanAngles=new Vec3(.77f*MathF.PI/180f,-5.94f*MathF.PI/180f,-89.55f*MathF.PI/180f);
carrierStart.rotation.ApplyEulerAngles(in fanAngles);
var shooterDirection=new Vec3(157.09f-194.21f,154.66f-157.23f,0);
var startAxis=carrierStart.rotation.f;
Check(Math.Abs((startAxis.x*shooterDirection.x+startAxis.y*shooterDirection.y)
 / (MathF.Sqrt(startAxis.x*startAxis.x+startAxis.y*startAxis.y)*Length(shooterDirection)))>.99f,
 "the supplied windmill axis is not aligned with the shooting lanes");
var (carrier,carrierSync)=AddSynched(mechanismMission.Scene,"windmill_carrier",carrierStart,"adimi_mechanism_windmill");
var (fan,fanSync)=AddSynched(mechanismMission.Scene,"windmill",MatrixFrame.Identity,"adimi_mechanism_rotor");fan.Parent=carrier;
var trigger=new GameEntity("switch",MatrixFrame.At(190,150,8),"adimi_mechanism_trigger");mechanismMission.Scene.Entities.Add(trigger);
var triggerChild=new GameEntity("switch_body",MatrixFrame.Identity){Parent=trigger};mechanismMission.Scene.Entities.Add(triggerChild);
var speedTrigger=new GameEntity("speed_switch",MatrixFrame.At(192,150,8),"adimi_mechanism_speed");mechanismMission.Scene.Entities.Add(speedTrigger);
var speedChild=new GameEntity("speed_body",MatrixFrame.Identity){Parent=speedTrigger};mechanismMission.Scene.Entities.Add(speedChild);
var unrelatedStart=MatrixFrame.At(-25f,30f,1f);
var (unrelated,_)=AddSynched(mechanismMission.Scene,"unrelated_prop",unrelatedStart);unrelated.AddScript(new WindMill());
var (shooter,shooterAgent)=AddPlayer(mechanismMission,"Shooter",0,0,20);
mechanism.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("toggle ready"),"standalone mechanism did not initialize without archery");
Check(trigger.GetFirstScriptOfType<AdimiToolsMechanismHitObserver>()!=null,"tag-only trigger did not receive its server-side missile-hit observer");
Check(speedTrigger.GetFirstScriptOfType<AdimiToolsMechanismHitObserver>()!=null,"speed trigger did not receive its server-side missile-hit observer");
Check(arm.Flags.HasFlag(BodyFlags.Moveable)&&carrier.Flags.HasFlag(BodyFlags.Moveable)&&fan.Flags.HasFlag(BodyFlags.Moveable),"moving collision was not prepared before the first trigger");
var stowedArm=arm.GetFrame();var stowedCarrier=carrier.GetFrame();var raised=stowedArm.rotation;
Check(Close(raised.s.x/Length(raised.s),1f)&&Close(raised.f.z/Length(raised.f),MathF.Sin(-10.20f*MathF.PI/180f))
 &&Close(raised.u.z/Length(raised.u),MathF.Cos(-10.20f*MathF.PI/180f)),"the arm did not start in its stowed pose");
Check(Math.Abs(carrier.GlobalPosition.x-194.21f)<.03f&&Math.Abs(carrier.GlobalPosition.y-146.52f)<.03f
 &&Math.Abs(carrier.GlobalPosition.z-29.85f)<.03f,"the windmill did not start in its high position");
var expectedRaisedFan=MatrixFrame.Identity;
var raisedFanAngles=new Vec3(.23f*MathF.PI/180f,-52.70f*MathF.PI/180f,-90.87f*MathF.PI/180f);
expectedRaisedFan.rotation.ApplyEulerAngles(in raisedFanAngles);
Check(Dot(carrier.GetFrame().rotation.f,expectedRaisedFan.rotation.f)>0.9999f,"stowed windmill axis changed");
GameNetwork.Directed.Clear();mechanism.Synchronize(shooter.Network);
Check(GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is SetMissionObjectFrame f && f.Id==armSync.Id && f.Frame.Equals(stowedArm))
 &&GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is SetMissionObjectFrame f && f.Id==carrierSync.Id && f.Frame.Equals(stowedCarrier)),
 "a joining player did not receive the initial stowed position");
var collision=new AttackCollisionData{IsMissile=true,CollisionGlobalPosition=trigger.GlobalPosition};
var projectile=new MissionWeapon{CurrentUsageItem=new WeaponComponentData{WeaponClass=WeaponClass.Arrow,IsRangedWeapon=true}};
mechanismMission.CurrentTime=1;
mechanism.OnRegisterBlow(shooterAgent,null!,new WeakGameEntity(triggerChild),new Blow(),ref collision,in projectile);
Check(AdimiToolsNotifier.Messages.Any(x=>x.Item2.Contains("正在放下")),"the first lift-control hit did not lower the windmill");
Check(arm.Flags.HasFlag(BodyFlags.Moveable)&&carrier.Flags.HasFlag(BodyFlags.Moveable)&&fan.Flags.HasFlag(BodyFlags.Moveable),"ranged hit did not prepare collision recursively");
mechanismMission.CurrentTime=1.1;
mechanism.OnRegisterBlow(shooterAgent,null!,new WeakGameEntity(triggerChild),new Blow(),ref collision,in projectile);
mechanismMission.CurrentTime=2.5;mechanism.OnMissionTick(.1f);
Check(!arm.GetFrame().Equals(armStart)&&!arm.GetFrame().Equals(stowedArm)&&arm.GlobalPosition.Equals(armStart.origin),"arm did not lower around its fixed pivot");
Check(Close(Length(arm.GetFrame().rotation.s),1.9f)&&Close(Length(arm.GetFrame().rotation.f),2.751f)&&Close(Length(arm.GetFrame().rotation.u),1.513f),"arm scale changed during motion");
var carrierIntermediate=carrier.GetFrame().rotation;
Check(Close(Length(carrierIntermediate.s),1f)&&Close(Length(carrierIntermediate.f),1f)&&Close(Length(carrierIntermediate.u),1f)
 && Close(Dot(carrierIntermediate.s,carrierIntermediate.f),0f)&&Close(Dot(carrierIntermediate.s,carrierIntermediate.u),0f),"windmill inherited scale or shear");
Check(Close(fan.GetFrame().rotation.s.x,MathF.Cos(1.25f))&&Close(fan.GetFrame().rotation.s.z,-MathF.Sin(1.25f))&&!fan.LastTeleportation,"server blade collider did not rotate at native speed without teleporting");
Check(GameNetwork.Messages.Any(x=>x.msg is SetMissionObjectFrameOverTime m && m.Id==fanSync.Id && x.flags==GameNetwork.EventBroadcastFlags.None),"rotor phase was not sent without replay growth");
GameNetwork.Directed.Clear();mechanism.Synchronize(shooter.Network);
foreach(var sync in new[]{armSync,carrierSync,fanSync})
{
 Check(GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is AddMissionObjectBodyFlags body && body.Id==sync.Id && body.Flags.HasFlag(BodyFlags.Moveable)),"late join missed mechanism collision flags");
 Check(GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is SetMissionObjectFrame frame && frame.Id==sync.Id),"late join missed mechanism pose");
}
Check(GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is SetMissionObjectFrameOverTime m && m.Id==fanSync.Id),"late join missed ongoing rotor movement");
Check(GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is SetMissionObjectFrame m && m.Id==fanSync.Id && Close(m.Frame.rotation.s.x,MathF.Cos(1.25f))),"late join received the wrong blade phase");
Check(GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is SetMissionObjectFrameOverTime m && m.Id==fanSync.Id && Close(m.Frame.rotation.s.x,MathF.Cos(1.325f))),"late join received the wrong future blade phase");
mechanismMission.CurrentTime=4;mechanism.OnMissionTick(.1f);
Check(arm.GetFrame().Equals(armStart)&&carrier.GetFrame().Equals(carrierStart),"first hit did not lower both components after three seconds");
Check(Close(fan.GetFrame().rotation.s.x,MathF.Cos(2f))&&Close(fan.GetFrame().rotation.s.z,-MathF.Sin(2f)),"windmill phase snapped at the lowered endpoint");
shooterAgent.Position=trigger.GlobalPosition;
collision.IsMissile=false;
var melee=new MissionWeapon{CurrentUsageItem=new WeaponComponentData{WeaponClass=WeaponClass.OneHanded,IsMeleeWeapon=true}};
mechanismMission.CurrentTime=4.1;mechanism.OnRegisterBlow(shooterAgent,null!,new WeakGameEntity(trigger),new Blow(),ref collision,in melee);
Check(AdimiToolsNotifier.Messages.Any(x=>x.Item2.Contains("正在收起")),"the second lift-control hit did not stow the windmill");
mechanismMission.CurrentTime=7.1;mechanism.OnMissionTick(.1f);
Check(arm.GetFrame().Equals(stowedArm)&&carrier.GetFrame().Equals(stowedCarrier),"second hit did not stow both components after three seconds");
Check(Close(fan.GetFrame().rotation.s.x,MathF.Cos(3.55f))&&Close(fan.GetFrame().rotation.s.z,-MathF.Sin(3.55f)),"windmill phase snapped at the restored endpoint");
mechanismMission.CurrentTime=8.1;mechanism.OnMissionTick(.1f);
Check(arm.GetFrame().Equals(stowedArm)&&Close(fan.GetFrame().rotation.s.x,MathF.Cos(4.05f)),"blades stopped or reset while the mechanism was stowed");
// The separate speed control accepts remote shots without changing the arm.
shooterAgent.Position=new Vec3(0,0,0);collision.IsMissile=true;collision.CollisionGlobalPosition=speedTrigger.GlobalPosition;
mechanismMission.CurrentTime=8.5;mechanism.OnRegisterBlow(shooterAgent,null!,new WeakGameEntity(speedChild),new Blow(),ref collision,in projectile);
Check(arm.GetFrame().Equals(stowedArm)&&Close(fan.GetFrame().rotation.s.x,MathF.Cos(4.25f))
 &&Close(fan.GetFrame().rotation.s.z,-MathF.Sin(4.25f)),"switching to 1000 moved the arm or snapped the rotor phase");
Check(AdimiToolsNotifier.Messages.Any(x=>x.Item2.Contains("1000")),"speed switch did not report 1000");
Check(unrelated.GetFrame().Equals(unrelatedStart),"the large windmill speed control moved an unrelated prop");
Check(GameNetwork.Messages.Any(x=>x.msg is SetMissionObjectFrameOverTime m && m.Id==fanSync.Id
 && Close(m.Frame.rotation.s.x,MathF.Cos(4.4f))),"new speed was not sent to clients immediately");
mechanismMission.CurrentTime=8.8;mechanism.OnMissionTick(.1f);
Check(Close(fan.GetFrame().rotation.s.x,MathF.Cos(4.55f)),"1000 speed did not advance at one radian per second");
mechanism.OnRegisterBlow(shooterAgent,null!,new WeakGameEntity(speedChild),new Blow(),ref collision,in projectile);
GameNetwork.Directed.Clear();mechanism.Synchronize(shooter.Network);
Check(GameNetwork.Directed.Any(x=>x.receiver==shooter.Network && x.msg is SetMissionObjectFrameOverTime m && m.Id==fanSync.Id
 && Close(m.Frame.rotation.s.x,MathF.Cos(4.70f))),"late join did not receive the accelerated rotor phase");
collision.CollisionGlobalPosition=trigger.GlobalPosition;
mechanism.OnRegisterBlow(shooterAgent,null!,new WeakGameEntity(triggerChild),new Blow(),ref collision,in projectile);
// A separate control's cooldown must not block the arm; speed can change during motion.
mechanismMission.CurrentTime=9.1;shooterAgent.Position=speedTrigger.GlobalPosition;collision.IsMissile=false;collision.CollisionGlobalPosition=speedTrigger.GlobalPosition;
mechanism.OnRegisterBlow(shooterAgent,null!,new WeakGameEntity(speedTrigger),new Blow(),ref collision,in melee);
Check(Close(fan.GetFrame().rotation.s.x,MathF.Cos(4.85f)),"returning to 500 snapped the rotor phase");
Check(AdimiToolsNotifier.Messages.Any(x=>x.Item2.Contains("500")),"speed switch did not report 500");
mechanismMission.CurrentTime=9.6;mechanism.OnMissionTick(.1f);
Check(!arm.GetFrame().Equals(stowedArm)&&!arm.GetFrame().Equals(armStart),"the independent lift trigger was blocked by speed cooldown");
Check(Close(fan.GetFrame().rotation.s.x,MathF.Cos(5.10f)),"500 speed did not resume at half a radian per second");
var (cancelArm,cancelSync)=AddSynched(mechanismMission.Scene,"cancel_arm",armStart);
var cancelMotion=new AdimiToolsMechanicalArmMotion(cancelArm,cancelSync);
cancelMotion.SetRaised(true,200);cancelMotion.SetRaised(false,200);cancelMotion.Tick(205);
Check(cancelArm.GetFrame().Equals(armStart),"immediate cancellation restarted the arm");
cancelMotion.SetRaised(true,210);cancelMotion.Tick(211.5);cancelMotion.SetRaised(false,211.5);cancelMotion.Tick(214.5);
Check(cancelArm.GetFrame().Equals(armStart),"interrupted rotation did not return to its original pose");
mechanism.OnRemoveBehavior();
// Existing maps without the optional speed button continue to start at 500.
speedTrigger.Tags.Remove("adimi_mechanism_speed");
var originalOnly=new AdimiToolsMechanismBehavior{Mission=mechanismMission};originalOnly.AfterStart();
Check(AdimiToolsConsoleLog.Logs.Last().Contains("toggle ready"),"old maps without the new speed control must still initialize");
originalOnly.OnRemoveBehavior();
Console.WriteLine("PASS: independent remote/melee controls, two speeds, rotor continuity, physical sync and late join.");
