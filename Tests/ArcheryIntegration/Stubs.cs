namespace TaleWorlds.Library
{
 public struct Vec2
 {
  public float x,y; public Vec2(float a,float b){x=a;y=b;}
  public float LengthSquared=>x*x+y*y;
  public Vec2 Normalized(){float l=MathF.Sqrt(LengthSquared);return l==0?this:new Vec2(x/l,y/l);}
 }
 public struct Vec3
 {
  public float x,y,z; public Vec3(float a,float b,float c){x=a;y=b;z=c;}
  public bool IsValid=>float.IsFinite(x)&&float.IsFinite(y)&&float.IsFinite(z);
  public float DistanceSquared(Vec3 v)=>(x-v.x)*(x-v.x)+(y-v.y)*(y-v.y)+(z-v.z)*(z-v.z);
  public Vec2 AsVec2=>new(x,y);
  public static Vec3 operator +(Vec3 a,Vec3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
  public static Vec3 operator -(Vec3 a,Vec3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
  public static Vec3 operator *(Vec3 a,float value)=>new(a.x*value,a.y*value,a.z*value);
 }
 public struct Mat3
 {
  public Vec3 s,f,u;
  public void ApplyEulerAngles(in Vec3 e)
  {
   float c=MathF.Cos(e.z),n=MathF.Sin(e.z);Vec3 x=s*c+f*n,y=f*c-s*n;s=x;f=y;
   c=MathF.Cos(e.x);n=MathF.Sin(e.x);y=f*c+u*n;Vec3 z=u*c-f*n;f=y;u=z;
   c=MathF.Cos(e.y);n=MathF.Sin(e.y);x=s*c-u*n;z=u*c+s*n;s=x;u=z;
  }
  public void RotateAboutForward(float a){float c=MathF.Cos(a),n=MathF.Sin(a);Vec3 x=s*c-u*n,z=u*c+s*n;s=x;u=z;}
  public Vec3 TransformToParent(Vec3 v)=>s*v.x+f*v.y+u*v.z;
  public Mat3 TransformToParent(Mat3 m)=>new(){s=TransformToParent(m.s),f=TransformToParent(m.f),u=TransformToParent(m.u)};
 }
 public struct MatrixFrame
 {
  public Vec3 origin; public Mat3 rotation;
  public static MatrixFrame Identity=>At(0,0);
  public static MatrixFrame At(float x,float y,float z=0)=>new(){origin=new Vec3(x,y,z),rotation=new Mat3{s=new Vec3(1,0,0),f=new Vec3(0,1,0),u=new Vec3(0,0,1)}};
  public MatrixFrame TransformToParent(MatrixFrame m)=>new(){origin=origin+rotation.TransformToParent(m.origin),rotation=rotation.TransformToParent(m.rotation)};
 }
}
namespace TaleWorlds.Core
{
 public enum WeaponClass { Arrow,Bolt,Bow,Crossbow,Thrown,OneHanded }
 public sealed class WeaponComponentData
 {
  public WeaponClass WeaponClass {get;set;}
  public bool IsMeleeWeapon {get;set;}
  public bool IsRangedWeapon {get;set;}
 }
}
namespace TaleWorlds.Engine
{
 using TaleWorlds.Library;
 using TaleWorlds.MountAndBlade;
 [Flags] public enum BodyFlags { None=0, Disabled=1, Moveable=16 }
 public class ScriptComponentBehavior {}
 public struct WeakGameEntity
 {
  public GameEntity? Entity; public WeakGameEntity(GameEntity e){Entity=e;}
  public bool IsValid=>Entity!=null;
 }
 public sealed class GameEntity
 {
  private readonly List<object> _scripts=new();
  private readonly List<GameEntity> _children=new();
  private MatrixFrame _frame;
  private GameEntity? _parent;
  public GameEntity(string name, MatrixFrame frame, params string[] tags){Name=name;_frame=frame;Tags=tags.ToList();}
  public string Name{get;}
  public bool SceneVisible{get;set;}=true;
  public List<string> Tags{get;}
  public GameEntity? Parent{get=>_parent;set{_parent?._children.Remove(this);_parent=value;_parent?._children.Add(this);}}
  public BodyFlags Flags{get;private set;}
  public bool LastTeleportation{get;private set;}=true;
  public Vec3 GlobalPosition=>GetGlobalFrame().origin;
  public MatrixFrame GetFrame()=>_frame;
  public MatrixFrame GetGlobalFrame()=>Parent is null?_frame:Parent.GetGlobalFrame().TransformToParent(_frame);
  public void SetFrame(ref MatrixFrame frame)=>_frame=frame;
  public void SetLocalFrame(ref MatrixFrame frame,bool isTeleportation){_frame=frame;LastTeleportation=isTeleportation;}
  public void AddBodyFlags(BodyFlags flags,bool applyToChildren){Flags|=flags;if(applyToChildren)foreach(var child in _children)child.AddBodyFlags(flags,true);}
  public bool HasTag(string tag)=>Tags.Contains(tag);
  public bool GetVisibilityExcludeParents()=>SceneVisible;
  public T? GetFirstScriptOfType<T>() where T:class =>_scripts.OfType<T>().FirstOrDefault();
  public void AddScript(object obj){_scripts.Add(obj);if(obj is SynchedMissionObject s)s.Entity=this;}
  public void CreateAndAddScriptComponent(string name,bool callScriptCallbacks){if(name=="AdimiToolsArcheryControl")_scripts.Add(new AdimiDuel_Server.Duel.AdimiToolsArcheryControl());if(name=="AdimiToolsMechanismHitObserver")_scripts.Add(new AdimiDuel_Server.Duel.AdimiToolsMechanismHitObserver());}
  public static GameEntity? CreateFromWeakEntity(WeakGameEntity e)=>e.Entity;
 }
 public sealed class VolumeBox
 {
  public float MinX,MaxX,MinY,MaxY;
  public bool IsPointIn(Vec3 p)=>p.x>=MinX&&p.x<=MaxX&&p.y>=MinY&&p.y<=MaxY;
 }
 public sealed class Path
 {
  public int NumberOfPoints=>2; public float TotalDistance=>10f;
  public MatrixFrame GetFrameForDistance(float d)=>MatrixFrame.At(d,2*MathF.Sin(MathF.PI*d/10));
 }
 public sealed class Scene
 {
  public List<GameEntity> Entities{get;}=new();
  public Dictionary<string,Path> Paths{get;}=new();
  public IEnumerable<GameEntity> FindEntitiesWithTag(string tag)=>Entities.Where(e=>e.HasTag(tag));
  public Path? GetPathWithName(string name)=>Paths.GetValueOrDefault(name);
 }
 public readonly struct WorldPosition
 {
  private readonly Vec3 _position; public WorldPosition(Scene scene,Vec3 position){_position=position;}
  public Vec3 GetGroundVec3()=>_position;
 }
}
namespace TaleWorlds.MountAndBlade.Network.Messages { public class GameNetworkMessage {} }
namespace TaleWorlds.MountAndBlade
{
 using TaleWorlds.Engine;
 using TaleWorlds.Library;
 using TaleWorlds.Core;
 using TaleWorlds.MountAndBlade.Network.Messages;
 public readonly record struct MissionObjectId(int Id,bool CreatedAtRuntime=false);
 public enum AgentState { Active,Deleted }
 public struct Blow {}
 public struct AttackCollisionData { public bool IsMissile{get;set;} public int AffectorWeaponSlotOrMissileIndex{get;set;} public Vec3 CollisionGlobalPosition{get;set;} }
 public struct MissionWeapon { public bool IsEmpty{get;set;} public WeaponComponentData? CurrentUsageItem{get;set;} }
 public class MissionLogic
 {
  public Mission Mission{get;set;}=null!;
  public virtual void AfterStart(){}
  public virtual void OnMissionTick(float dt){}
  public virtual void OnRegisterBlow(Agent attacker,Agent victim,WeakGameEntity entity,Blow blow,ref AttackCollisionData collision,in MissionWeapon weapon){}
  public virtual void OnClearScene(){}
  public virtual void OnRemoveBehavior(){}
 }
 public class MissionObject:ScriptComponentBehavior
 {
  protected virtual bool OnHit(Agent attackerAgent,int damage,Vec3 impactPosition,Vec3 impactDirection,in MissionWeapon weapon,int affectorWeaponSlotOrMissileIndex,ScriptComponentBehavior attackerScriptComponentBehavior,out bool reportDamage,out float finalDamage,out float fireDamage,out float modifiedFireDamage)
  {reportDamage=false;finalDamage=0;fireDamage=0;modifiedFireDamage=0;return false;}
 }
 public class SynchedMissionObject:MissionObject
 {
  private static int _next;
  public GameEntity Entity{get;set;}=null!;
  public MissionObjectId Id{get;}=new(++_next);
  public bool IsDisabled{get;set;}
  public bool Visible{get;set;}=true;
  public BodyFlags Flags{get;set;}
  public int Bursts{get;set;}
  public void SetFrameSynched(ref MatrixFrame frame,bool isClient=false)=>Entity.SetFrame(ref frame);
  public void SetVisibleSynched(bool visible,bool forceChildrenVisible=false)=>Visible=visible;
  public void AddBodyFlagsSynched(BodyFlags flags,bool applyToChildren)=>Flags|=flags;
  public void RemoveBodyFlagsSynched(BodyFlags flags,bool applyToChildren)=>Flags&=~flags;
  public void BurstParticlesSynched(bool doChildren=true)=>Bursts++;
 }
 public sealed class DestructableComponent:SynchedMissionObject {}
 public sealed class WindMill:ScriptComponentBehavior {}
 public sealed class NetworkCommunicator
 {
  public bool IsServerPeer{get;set;}
  public bool IsConnectionActive{get;set;}=true;
  public bool IsSynchronized{get;set;}=true;
  public MissionPeer? Peer{get;set;}
  public T? GetComponent<T>() where T:class=>Peer as T;
 }
 public sealed class MissionPeer
 {
  public string Name{get;set;}="";
  public Agent? ControlledAgent{get;set;}
  public Agent? FollowedAgent{get;set;}
  public NetworkCommunicator Network{get;}=new();
  public NetworkCommunicator GetNetworkPeer()=>Network;
 }
 public sealed class Agent
 {
  public enum StopUsingGameObjectFlags { None }
  public AgentState State{get;set;}
  public bool IsHuman{get;set;}=true;
  public bool IsMount{get;set;}
  public bool Active{get;set;}=true;
  public bool Fading{get;set;}
  public float Health{get;set;}=100;
  public Agent? MountAgent{get;set;}
  public Agent? RiderAgent{get;set;}
  public MissionPeer? MissionPeer{get;set;}
  public Vec3 Position{get;set;}
  public Vec3 LookDirection{get;set;}=new Vec3(0,1,0);
  public bool IsUsingGameObject{get;set;}
  public int Index{get;set;}
  public bool IsActive()=>Active;
  public bool IsFadingOut()=>Fading;
  public void TeleportToPosition(Vec3 position)=>Position=position;
  public Vec3 GetEyeGlobalPosition()=>Position+new Vec3(0,0,1.7f);
  public void StopUsingGameObject(bool isSuccessful,StopUsingGameObjectFlags flags)=>IsUsingGameObject=false;
 }
 public sealed class Mission
 {
  private readonly Dictionary<Type,object> _behaviors=new();
  public Scene Scene{get;}=new();
  public bool IsFinalized{get;set;}
  public List<Agent> AllAgents{get;}=new();
  public double CurrentTime{get;set;}
  public T? GetMissionBehavior<T>() where T:class =>_behaviors.GetValueOrDefault(typeof(T)) as T;
  public void Add<T>(T behavior) where T:class { _behaviors[typeof(T)]=behavior;if(behavior is MissionLogic logic)logic.Mission=this; }
 }
 public static class GameNetwork
 {
  [Flags] public enum EventBroadcastFlags{None=0,AddToMissionRecord=16}
  public static bool IsServer{get;set;}=true;
  public static List<NetworkCommunicator> NetworkPeers{get;}=new();
  public static List<(GameNetworkMessage msg,EventBroadcastFlags flags)> Messages{get;}=new();
  public static List<(NetworkCommunicator receiver,GameNetworkMessage msg)> Directed{get;}=new();
  private static NetworkCommunicator? _receiver;
  private static GameNetworkMessage? _last;
  public static void BeginBroadcastModuleEvent(){_last=null;}
  public static void BeginModuleEventAsServer(NetworkCommunicator net){_last=null;_receiver=net;}
  public static void WriteMessage(GameNetworkMessage msg){_last=msg;Messages.Add((msg,EventBroadcastFlags.None));if(_receiver!=null)Directed.Add((_receiver,msg));}
  public static void EndBroadcastModuleEvent(EventBroadcastFlags flags){if(_last!=null)Messages[^1]=(_last,flags);}
  public static void EndModuleEventAsServer(){_receiver=null;}
 }
}
namespace NetworkMessages.FromServer
{
 using TaleWorlds.Engine;
 using TaleWorlds.Library;
 using TaleWorlds.MountAndBlade;
 using TaleWorlds.MountAndBlade.Network.Messages;
 public sealed class SetMissionObjectFrame:GameNetworkMessage { public SetMissionObjectFrame(MissionObjectId id,ref MatrixFrame frame){Id=id;Frame=frame;} public MissionObjectId Id{get;} public MatrixFrame Frame{get;} }
 public sealed class SetMissionObjectFrameOverTime:GameNetworkMessage { public SetMissionObjectFrameOverTime(MissionObjectId id,ref MatrixFrame frame,float duration){Id=id;Frame=frame;Duration=duration;} public MissionObjectId Id{get;} public MatrixFrame Frame{get;} public float Duration{get;} }
 public sealed class SetMissionObjectVisibility:GameNetworkMessage { public SetMissionObjectVisibility(MissionObjectId id,bool visible){Id=id;Visible=visible;} public MissionObjectId Id{get;} public bool Visible{get;} }
 public sealed class AddMissionObjectBodyFlags:GameNetworkMessage { public AddMissionObjectBodyFlags(MissionObjectId id,BodyFlags flags,bool applyToChildren){Id=id;Flags=flags;} public MissionObjectId Id{get;} public BodyFlags Flags{get;} }
 public sealed class RemoveMissionObjectBodyFlags:GameNetworkMessage { public RemoveMissionObjectBodyFlags(MissionObjectId id,BodyFlags flags,bool applyToChildren){} }
 public sealed class AgentTeleportToFrame:GameNetworkMessage { public AgentTeleportToFrame(int index,Vec3 position,Vec2 direction){} }
}
namespace AdimiToolsShared { internal static class AdimiToolsConsoleLog {public static List<string> Logs{get;}=new();public static void Log(string msg)=>Logs.Add(msg);} }
namespace AdimiDuel_Server.Duel
{
 using TaleWorlds.Library;
 using TaleWorlds.MountAndBlade;
 internal static class AdimiToolsNotifier
 {
  public static List<(string,string)> Messages{get;}=new();
  public static void ServerSendMessageToPlayer(NetworkCommunicator net,string msg)=>Messages.Add((net.Peer?.Name??"",msg));
 }
 internal sealed class AdimiToolsMissionMultiplayerDuel:MissionLogic
 {
  public HashSet<MissionPeer> Busy{get;}=new();
  public bool IsPeerBusyForAiChallenge(MissionPeer peer)=>Busy.Contains(peer);
  public int CancelIncomingDuelRequestsForAiChallenge(MissionPeer peer)=>0;
 }
 internal sealed class AdimiToolsTeamBattleBehavior:MissionLogic
 {
  public bool IsPeerReserved(MissionPeer peer)=>false;
  public bool IsPositionInArena(Vec3 point)=>false;
 }
 internal sealed class AdimiToolsAiArenaBehavior:MissionLogic
 {
  public bool IsPeerReserved(MissionPeer peer)=>false;
  public bool IsPositionInArena(Vec3 point)=>false;
  public bool HasPendingAiRespawn(MissionPeer peer)=>false;
 }
}
