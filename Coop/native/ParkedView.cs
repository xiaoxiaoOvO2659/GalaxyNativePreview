using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native
{
    public sealed partial class NativeMod
    {
        [HarmonyPatch(typeof(SelectTool),"OnLeftClickDown")]
        private static class InspectParkedModule
        {
            private static bool Prefix(SelectTool __instance,Vector3 __0)
            {
                if(FleetRoom==null)return true;
                FleetRoom.CloseParked();
                if(!InspectingSubscription() || choosingDrop)return true;
                try{
                    if(!FleetRoom.PickParked(Grid.PosToCell(__0)))return true;
                    __instance.Select(null);
                    return false;
                }catch(Exception e){
                    FleetRoom.CloseParked();
                    Debug.LogWarning("[Galaxy Display] inspection "+e.GetBaseException().Message);
                    return true;
                }
            }
        }
        private sealed partial class PairRoom
        {
            // A snapshot carries presentation data only. There is no remote Clustercraft,
            // module, selectable, cargo, launch slot or additional save entity.
            private sealed class ParkedView
            {
                public string Name;
                public string[] Modules;
                public int[] Cells;
                public DisplayPose[] Poses;
                public ParkedStats Stats;
            }
            private sealed class ParkedStats
            {
                public int Crew,Range,MaxRange,Height;
                public float Fuel,Oxidizer;
                public float[] Stored,Temperature;
            }
            private static ParkedView ReadParked(LaunchPad pad,WorldContainer world)
            {
                var first=pad.LandedRocket;
                if(first==null || first.CraftInterface==null)return null;
                var craft=first.CraftInterface;
                var ship=craft.GetComponent<Clustercraft>();
                if(ship==null || ship.Status!=Clustercraft.CraftStatus.Grounded || craft.CurrentPad!=pad)return null;
                var modules=new List<string>();
                var cells=new List<int>();
                var poses=new List<DisplayPose>();
                var stored=new List<float>();
                var temperatures=new List<float>();
                foreach(var slot in craft.ClusterModules){
                    var part=slot.Get();
                    if(part==null)continue;
                    var building=part.GetComponent<BuildingComplete>();
                    int cell=Grid.PosToCell(part);
                    if(building==null || !InWorld(world,cell))continue;
                    modules.Add(building.Def.PrefabID);
                    cells.Add(cell);
                    poses.Add(SampleDisplay(part.gameObject,"module",building,true));
                    stored.Add(part.GetComponents<Storage>().Sum(s=>s.MassStored()));
                    var element=part.GetComponent<PrimaryElement>();
                    temperatures.Add(element==null?0:element.Temperature);
                }
                if(cells.Count==0 || cells.Count>64)return null;
                var result=new ParkedView{Name=Plain(ship.Name),Modules=modules.ToArray(),Cells=cells.ToArray(),Poses=poses.ToArray()};
                try{
                    var room=craft.GetInteriorWorld();
                    var info=new ParkedStats{
                        Crew=room==null?0:Components.LiveMinionIdentities.GetWorldItems(room.id).Count,
                        Range=ship.GetRangeInTiles(),MaxRange=ship.GetMaxRangeInTiles(),Height=craft.RocketHeight,
                        Fuel=craft.FuelRemaining,Oxidizer=craft.OxidizerPowerRemaining,
                        Stored=stored.ToArray(),Temperature=temperatures.ToArray()};
                    if(ValidStats(info,cells.Count))result.Stats=info;
                }catch(Exception e){Debug.LogWarning("[Galaxy Display] module stats "+e.GetBaseException().Message);}
                return result;
            }
            private static bool ValidStats(ParkedStats s,int count)
            {
                return s!=null && s.Crew>=0 && s.Crew<=10000 && s.Range>=0 && s.Range<=10000 &&
                    s.MaxRange>=0 && s.MaxRange<=10000 && s.Height>=0 && s.Height<=1024 &&
                    s.Fuel>=0 && s.Fuel<=1e9f && s.Oxidizer>=0 && s.Oxidizer<=1e9f &&
                    s.Stored!=null && s.Stored.Length==count && s.Stored.All(v=>v>=0 && v<=1e9f) &&
                    s.Temperature!=null && s.Temperature.Length==count && s.Temperature.All(v=>v>=0 && v<=1e6f);
            }

            private static void CheckParked(SceneEntry row,BuildingDef def,WorldContainer world)
            {
                var p=row.Parked;
                if(def==null || def.BuildingComplete==null || def.BuildingComplete.GetComponent<LaunchPad>()==null ||
                    p.Name==null || p.Name!=Plain(p.Name) || p.Modules==null || p.Cells==null ||
                    p.Modules.Length<1 || p.Modules.Length>64 || p.Cells.Length!=p.Modules.Length ||
                    (p.Poses!=null && p.Poses.Length!=p.Modules.Length) ||
                    (p.Stats!=null && !ValidStats(p.Stats,p.Modules.Length)))
                    throw new InvalidDataException("停靠火箭预览无效");
                for(int i=0;i<p.Cells.Length;i++){
                    var part=DefFor(p.Modules[i]);
                    if(p.Poses!=null)ValidatePose(p.Poses[i]);
                    if(!InWorld(world,p.Cells[i]) || part==null || part.BuildingComplete==null ||
                        part.BuildingComplete.GetComponent<RocketModuleCluster>()==null)
                        throw new InvalidDataException("停靠模块预览无效");
                }
            }

            private readonly Dictionary<int,List<SceneEntry>> parked=new Dictionary<int,List<SceneEntry>>();
            private GUIStyle parkedName;
            private static readonly System.Reflection.FieldInfo towerField=AccessTools.Field(typeof(LaunchPad),"tower");
            private static readonly System.Reflection.FieldInfo towerRows=AccessTools.Field(typeof(LaunchPad.LaunchPadTower),"towerAnimControllers");
            private static readonly System.Reflection.FieldInfo towerNames=AccessTools.Field(typeof(LaunchPad.LaunchPadTower),"towerBGAnimNames");
            private static readonly System.Reflection.FieldInfo towerRoutine=AccessTools.Field(typeof(LaunchPad.LaunchPadTower),"activeAnimationRoutine");
            private static readonly System.Reflection.FieldInfo towerCurrent=AccessTools.Field(typeof(LaunchPad.LaunchPadTower),"currentHeight");
            // A subscribed pad has no real engine. Let its own tower manage the
            // gantry behind the visual modules, including a retained empty tower.
            private static void RefreshTower(SceneEntry row)
            {
                if(row.Local==null || (!row.TowerHeight.HasValue && row.Parked==null))return;
                var pad=row.Local.GetComponent<LaunchPad>();
                if(pad==null || pad.HasRocket())return;
                int height=row.TowerHeight??0;
                if(height==0 && row.Parked!=null){
                    foreach(var id in row.Parked.Modules){
                        var engine=DefFor(id).BuildingComplete.GetComponent<RocketEngineCluster>();
                        if(engine!=null){height=Mathf.Clamp(engine.maxHeight,0,128);break;}
                    }
                }
                if(height<8)height=0;
                var tower=towerField==null?null:towerField.GetValue(pad) as LaunchPad.LaunchPadTower;
                if(tower==null){pad.maxTowerHeight=height;return;} // OnSpawn reads this field.
                if(!pad.isActiveAndEnabled)return;
                if(pad.maxTowerHeight!=height)tower.SetTowerHeight(height);
                // The viewer may stay paused forever. On the replica only, display the
                // final native tower rows without waiting for its timed construction.
                if(towerCurrent==null || towerRoutine==null || towerRows==null || towerNames==null ||
                    (int)towerCurrent.GetValue(tower)==height)return;
                var rows=towerRows.GetValue(tower) as List<KBatchedAnimController>;
                var clips=towerNames.GetValue(tower) as string[];
                if(rows==null || rows.Count<height || clips==null || clips.Length==0)return;
                var routine=towerRoutine.GetValue(tower) as Coroutine;
                if(routine!=null){pad.StopCoroutine(routine);towerRoutine.SetValue(tower,null);}
                for(int i=0;i<rows.Count;i++){
                    var a=rows[i];
                    if(a==null)continue;
                    string clip=clips[i%clips.Length]+(i<height?"_on":"_off");
                    a.initialAnim=clip;
                    a.Play(clip,KAnim.PlayMode.Paused);
                    a.UpdateAnim(0);
                }
                towerCurrent.SetValue(tower,height);
            }
            private static void RefreshTowers(List<SceneEntry> rows)
            {
                foreach(var row in rows)if(row.TowerHeight.HasValue || row.Parked!=null){
                    try{RefreshTower(row);}
                    catch(Exception e){Debug.LogWarning("[Galaxy Display] tower "+row.Cell+" "+e.GetBaseException().Message);}
                }
            }
            private void RememberParked(int world,List<SceneEntry> rows)
            {
                RefreshTowers(rows);
                RememberDisplay(world,rows);
                var list=rows.Where(e=>e.Parked!=null && e.Local!=null).ToList();
                if(list.Count==0)parked.Remove(world);
                else parked[world]=list;
                if(parkedPanel!=null && world==inspectedWorld){
                    try{
                        var match=list.FirstOrDefault(e=>e.Cell==inspectedPad && e.Parked.Name==inspectedName);
                        if(match==null || Grid.Visible[inspectedCell]==0 || Grid.Visible[inspectedPad]==0)CloseParked();
                        else{
                            int index=Array.IndexOf(match.Parked.Cells,inspectedCell);
                            if(index<0 || match.Parked.Modules[index]!=inspectedModule)CloseParked();
                            else{
                                CloseParked();
                                ShowParked(world,match,index);
                            }
                        }
                    }catch(Exception e){CloseParked();Debug.LogWarning("[Galaxy Display] refresh "+e.GetBaseException().Message);}
                }
            }

            private RectTransform parkedPanel;
            private int inspectedWorld=-1;
            private int inspectedCell,inspectedPad;
            private string inspectedName,inspectedModule;
            internal void CloseParked()
            {
                if(parkedPanel!=null){
                    parkedPanel.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(parkedPanel.gameObject);
                }
                parkedPanel=null;inspectedWorld=-1;
            }
            internal bool PickParked(int cell)
            {
                List<SceneEntry> list;
                int world=ClusterManager.Instance.activeWorldId;
                if(move!=null || showingWorld!=world || !binding.IsCrewless(world) || !Grid.IsValidCell(cell) ||
                    Grid.WorldIdx[cell]!=world || Grid.Visible[cell]==0 || !parked.TryGetValue(world,out list))return false;
                foreach(var e in list){
                    if(e.Local==null || Grid.Visible[e.Cell]==0)continue;
                    var pad=e.Local.GetComponent<LaunchPad>();
                    if(pad==null?e.Local.GetComponent<ViewBuilding136>()==null:pad.HasRocket())continue;
                    var p=e.Parked;
                    for(int i=0;i<p.Cells.Length;i++){
                        int origin=p.Cells[i];
                        var def=DefFor(p.Modules[i]);
                        if(Grid.Visible[origin]==0 || !def.PlacementOffsets.Any(offset=>Grid.OffsetCell(origin,offset)==cell))continue;
                        if(!showing.Any(v=>v.Cell==origin && v.Target.Module==def && v.Anchor==e.Local &&
                            v.View!=null && v.View.activeInHierarchy))continue;
                        return ShowParked(world,e,i);
                    }
                }
                return false;
            }
            private bool ShowParked(int world,SceneEntry entry,int index)
            {
                var p=entry.Parked;
                var module=Plain(DefFor(p.Modules[index]).Name);
                var selector=WorldSelector.Instance;
                if(selector==null)return false;
                var canvas=selector.GetComponentInParent<Canvas>();
                var style=selector.GetComponentInChildren<LocText>(true);
                if(canvas==null || style==null || style.font==null)return false;
                var parent=canvas.rootCanvas.transform as RectTransform;
                if(parent==null)return false;
                flightFont=style.font;
                inspectedWorld=world;
                inspectedCell=p.Cells[index];inspectedPad=entry.Cell;
                inspectedName=p.Name;inspectedModule=p.Modules[index];
                var s=p.Stats;
                parkedPanel=Box(parent,"Galaxy Parked Inspection",22,0,380,s==null?170:252);
                var root=parkedPanel;
                root.anchorMin=root.anchorMax=root.pivot=new Vector2(0,0.5f);
                root.localScale=Vector3.one*Mathf.Clamp(parent.rect.width/1100f,0.6f,1);
                Fill(root,new Color(0.117f,0.10f,0.16f,0.98f),true);
                Fill(Box(root,"Bar",0,0,380,46),new Color(0.28f,0.24f,0.35f));
                Fill(Box(root,"Accent",0,0,5,46),teal);
                Label(root,"Source",18,6,282,34,16,teal,(binding.Host?"好友":"房主")+"的火箭  ·  只读快照");
                var close=Box(root,"Close",310,7,58,32);
                Click(close,Fill(close,new Color(0.32f,0.29f,0.42f),true),CloseParked);
                Label(close,"Text",0,0,58,32,16,light,"关闭").alignment=TMPro.TextAlignmentOptions.Center;
                Label(root,"Name",18,51,344,34,22,light,string.IsNullOrWhiteSpace(p.Name)?"火箭":p.Name).fontStyle=TMPro.FontStyles.Bold;
                Label(root,"Module",18,88,250,27,16,teal,module);
                Label(root,"Index",268,88,94,27,14,teal,"模块 "+(index+1)+" / "+p.Cells.Length).alignment=TMPro.TextAlignmentOptions.MidlineRight;
                if(s==null)Label(root,"Hint",18,126,344,26,15,subtle,"请刷新订阅以获取详细属性");
                else{
                    string temperature=GameUtil.GetFormattedTemperature(s.Temperature[index]).Replace("°C"," 摄氏度").Replace("°F"," 华氏度");
                    Label(root,"Storage",18,117,344,32,15,light,"模块储量 "+s.Stored[index].ToString("0.##")+" kg     温度 "+temperature);
                    Label(root,"Crew",18,151,344,26,16,light,"乘员 "+s.Crew+" 人     高度 "+s.Height+" 格     续航 "+s.Range+" / "+s.MaxRange+" 格");
                    Label(root,"Fuel",18,182,344,26,16,light,"燃料 "+s.Fuel.ToString("0.##")+" kg     氧化能力 "+s.Oxidizer.ToString("0.##"));
                    Label(root,"Hint",18,214,344,26,14,subtle,"数据来自上次订阅，点击其他模块切换查看");
                }
                return true;
            }
            internal void DrawParked()
            {
                if(Event.current.type!=EventType.Repaint || move!=null || CameraController.Instance==null ||
                    (ClusterMapScreen.Instance!=null && ClusterMapScreen.Instance.isActiveAndEnabled))return;
                int world=ClusterManager.Instance.activeWorldId;
                List<SceneEntry> list;
                if(!parked.TryGetValue(world,out list) || !binding.IsCrewless(world))return;
                var camera=CameraController.Instance.baseCamera;
                if(camera==null)return;
                if(parkedName==null)parkedName=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,
                    fontSize=14,richText=false,clipping=TextClipping.Clip};
                foreach(var e in list){
                    if(e.Local==null || Grid.Visible[e.Cell]==0 || Grid.WorldIdx[e.Cell]!=world)continue;
                    var pad=e.Local.GetComponent<LaunchPad>();
                    if(pad==null?e.Local.GetComponent<ViewBuilding136>()==null:pad.HasRocket())continue;
                    var p=e.Parked;
                    var anchor=camera.WorldToScreenPoint(Grid.CellToPosCBC(e.Cell,Grid.SceneLayer.BuildingFront));
                    if(anchor.z<=0 || anchor.x < -300 || anchor.x>Screen.width+300)continue;
                    float top=float.MaxValue;
                    for(int i=0;i<p.Cells.Length;i++){
                        int cell=p.Cells[i];
                        if(Grid.Visible[cell]==0 || Grid.WorldIdx[cell]!=world)continue;
                        var def=DefFor(p.Modules[i]);
                        var pos=Grid.CellToPosCBC(cell,Grid.SceneLayer.BuildingFront)+def.GetVisualizerOffset();
                        var start=camera.WorldToScreenPoint(pos-Vector3.right*(def.WidthInCells*0.5f));
                        var end=camera.WorldToScreenPoint(pos+Vector3.right*(def.WidthInCells*0.5f)+Vector3.up*def.HeightInCells);
                        top=Math.Min(top,Screen.height-end.y);
                        if(end.y<0 || start.y>Screen.height || end.x<=start.x || end.y<=start.y)continue;
                    }
                    if(top>=0 && top<Screen.height+30){
                        string name=string.IsNullOrWhiteSpace(p.Name)?"火箭":p.Name;
                        float w=Mathf.Clamp(parkedName.CalcSize(new GUIContent(name)).x+22,88,340);
                        GUI.Label(new Rect(anchor.x-w*0.5f,top-26,w,24),name,parkedName);
                    }
                }
            }
        }
    }
}
