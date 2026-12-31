using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GalaxyCoop.Native {
public sealed partial class NativeMod {
    // Retain the game Building type and def, never enter the placement, heat or save lifecycle.
    public sealed class ViewBuilding136:Building {
        protected override void OnSpawn(){}
        protected override void OnCleanUp(){}
    }
    public sealed class ViewTile136:KAnimGraphTileVisualizer {
        protected override void OnSpawn(){Refresh();}
        protected override void OnCleanUp(){}
    }
    private sealed class ViewConnections136:IUtilityNetworkMgr {
        internal UtilityConnections Bits;
        internal IUtilityNetworkMgr Names;
        public UtilityConnections GetConnections(int cell,bool built){return Bits;}
        public UtilityConnections GetDisplayConnections(int cell){return Bits;}
        public string GetVisualizerString(int cell){return Names.GetVisualizerString(Bits);}
        public string GetVisualizerString(UtilityConnections bits){return Names.GetVisualizerString(bits);}
        public bool CanAddConnection(UtilityConnections d,int c,bool b,out string why){why="Read only";return false;}
        public void AddConnection(UtilityConnections d,int c,bool b){}
        public void StashVisualGrids(){}
        public void UnstashVisualGrids(){}
        public void SetConnections(UtilityConnections d,int c,bool b){}
        public void ClearCell(int c,bool b){}
        public void ForceRebuildNetworks(){}
        public void AddToNetworks(int c,object o,bool b){}
        public void RemoveFromNetworks(int c,object o,bool b){}
        public object GetEndpoint(int cell){return null;}
        public UtilityNetwork GetNetworkForDirection(int cell,Direction direction){return null;}
        public UtilityNetwork GetNetworkForCell(int cell){return null;}
        public void AddNetworksRebuiltListener(System.Action<IList<UtilityNetwork>,ICollection<int>> listener){}
        public void RemoveNetworksRebuiltListener(System.Action<IList<UtilityNetwork>,ICollection<int>> listener){}
        public IList<UtilityNetwork> GetNetworks(){return new UtilityNetwork[0];}
    }
    [HarmonyPatch(typeof(HoverTextScreen),"BeginDrawing")]
    private static class Hover136 {
        private static void Postfix(HoverTextDrawer __result){
            if(FleetRoom==null || PlayerController.Instance==null || PlayerController.Instance.ActiveTool!=SelectTool.Instance ||
                !InspectingSubscription() || __result==null)return;
            try{
                var card=SelectTool.Instance.GetComponent<SelectToolHoverTextCard>();
                if(card!=null)FleetRoom.Hover136(Grid.PosToCell(Camera.main.ScreenToWorldPoint(KInputManager.GetMousePos())),card,__result);
            }catch(Exception ex){PairRoom.ViewWarning("preview hover",ex);}
        }
    }
    private sealed partial class PairRoom {
        internal void Hover136(int cell,SelectToolHoverTextCard card,HoverTextDrawer drawer){
            if(!Grid.IsValidCell(cell) || !Grid.IsVisible(cell))return;
            var mode=OverlayScreen.Instance.GetMode();
            if(objectWorld136==Grid.WorldIdx[cell] && mode!=OverlayModes.GasConduits.ID && mode!=OverlayModes.LiquidConduits.ID && mode!=OverlayModes.SolidConveyor.ID){
                int shown=0;
                foreach(var row in visibleObjects136.Values){
                    if(row.Cell!=cell || row.Local==null || shown>=4)continue;
                    string title=ObjectName136(row);
                    if(string.IsNullOrEmpty(title))continue;
                    drawer.BeginShadowBar(false);
                    try{
                        drawer.DrawText(title,card.Styles_Title.Standard);
                        if(row.Crop!=null){drawer.NewLine(0);drawer.DrawText(row.Crop.Summary(),card.Styles_BodyText.Standard);}
                        var stack=row.Items!=null && row.Items.Length!=0?row.Items[0]:null;
                        if(stack!=null){drawer.NewLine(0);drawer.DrawText(GameUtil.GetFormattedMass(stack.Mass),card.Styles_BodyText.Standard);}
                        float temp=stack!=null?stack.Temp:row.Temp;
                        if(temp>0){drawer.NewLine(0);drawer.DrawText(GameUtil.GetFormattedTemperature(temp),card.Styles_BodyText.Standard);}
                    }finally{drawer.EndShadowBar();}
                    shown++;
                }
            }
            if(visible135!=Grid.WorldIdx[cell] || mode135!=mode)return;
            foreach(var view in drawn135.Values){
                var l=view.Line;
                if(l.Cell!=cell || view.Root==null || mode135!=l.Def.ViewMode)continue;
                drawer.BeginShadowBar(false);
                try{
                    drawer.DrawText(l.Def.Name,card.Styles_Title.Standard);
                    drawer.NewLine(0);
                    drawer.DrawText(GameUtil.GetFormattedTemperature(l.Temp),card.Styles_BodyText.Standard);
                    var el=l.Mass>0?ElementLoader.FindElementByHash(l.Element):null;
                    if(el!=null){
                        drawer.NewLine(0);
                        drawer.DrawText(el.name+" "+GameUtil.GetFormattedMass(l.Mass)+" "+GameUtil.GetFormattedTemperature(l.ContentTemp),card.Styles_BodyText.Standard);
                    }
                }finally{drawer.EndShadowBar();}
                break;
            }
        }
        // Use a private instance of the original renderer, never its active simulation buffer.
        private sealed class NativePackets136 {
            private delegate void Quad(Vector2 p,Color32 color,float size,float fg,float highlight,Vector2I bl,Vector2I tl,Vector2I br,Vector2I tr);
            private readonly Quad add;
            internal readonly System.Action Begin,Cleanup;
            private readonly System.Action<float,int> end;
            private readonly Func<float,float> scale;
            private readonly Func<Element,Color32,Color32> color;
            private readonly Func<float,Color32> background;
            private readonly System.Action<string,Vector4> vector;
            private readonly float size,frames,fps;
            internal readonly ObjectLayer Layer;
            private static T Bind<T>(object o,string name) where T:class{
                return (T)(object)Delegate.CreateDelegate(typeof(T),o,AccessTools.Method(o.GetType(),name));
            }
            internal NativePackets136(ObjectLayer layer){
                Layer=layer;
                object vis=layer==ObjectLayer.SolidConduit?(object)Game.Instance.solidFlowVisualizer:
                    layer==ObjectLayer.GasConduit?Game.Instance.gasFlowVisualizer:Game.Instance.liquidFlowVisualizer;
                var tuning=AccessTools.Field(vis.GetType(),"tuning").GetValue(vis);
                var t=tuning.GetType();
                size=(float)AccessTools.Field(t,"size").GetValue(tuning);
                frames=Mathf.Max(1,(float)AccessTools.Field(t,"spriteCount").GetValue(tuning));
                fps=(float)AccessTools.Field(t,"framesPerSecond").GetValue(tuning);
                scale=Bind<Func<float,float>>(vis,"CalculateMassScale");
                color=Bind<Func<Element,Color32,Color32>>(vis,"GetContentsColor");
                if(layer==ObjectLayer.SolidConduit)background=Bind<Func<float,Color32>>(vis,"GetBackgroundColor");
                var mesh=Activator.CreateInstance(AccessTools.Inner(vis.GetType(),"ConduitFlowMesh"),true);
                Cleanup=Bind<System.Action>(mesh,"Cleanup");
                try{
                    Begin=Bind<System.Action>(mesh,"Begin");end=Bind<System.Action<float,int>>(mesh,"End");add=Bind<Quad>(mesh,"AddQuad");
                    vector=Bind<System.Action<string,Vector4>>(mesh,"SetVector");
                    var texture=Bind<System.Action<string,Texture2D>>(mesh,"SetTexture");
                    texture("_ForegroundTex",(Texture2D)AccessTools.Field(t,"foregroundTexture").GetValue(tuning));
                    texture("_BackgroundTex",(Texture2D)AccessTools.Field(t,"backgroundTexture").GetValue(tuning));
                }catch{Cleanup();throw;}
            }
            internal void Add(int cell,float mass,Element element){
                var pos=new Vector2(cell%Grid.WidthInCells,cell/Grid.WidthInCells);
                var bg=background==null?new Color32(255,255,255,255):background(mass);
                var bl=new Vector2I(0,0);var tl=new Vector2I(0,1);var br=new Vector2I(1,0);var tr=new Vector2I(1,1);
                add(pos,bg,background==null?size*scale(mass):size,0,0,bl,tl,br,tr);
                add(pos,color(element,bg),size*scale(mass),1,0,bl,tl,br,tr);
            }
            internal void Render(){
                vector("_SpriteSettings",new Vector4(1/frames,1,Mathf.Floor(Time.time*fps)%frames/frames,0));
                end(Grid.GetLayerZ(Grid.SceneLayer.FXFront),LayerMask.NameToLayer("MaskedOverlay"));
            }
        }
        private NativePackets136 nativePackets;
        private int packetCount135;
        private void DisposeLines135(){
            ClearLines135();lines135.Clear();
            if(nativePackets!=null){nativePackets.Cleanup();nativePackets=null;}
        }
        private void Packets135(){
            packetCount135=0;
            foreach(var view in drawn135.Values){
                var line=view.Line;
                if(!(line.Mass>0) || line.Def.ViewMode!=mode135 || view.Root==null)continue;
                var layer=line.Def.ObjectLayer;
                if(layer!=ObjectLayer.GasConduit && layer!=ObjectLayer.LiquidConduit && layer!=ObjectLayer.SolidConduit)continue;
                var el=ElementLoader.FindElementByHash(line.Element);
                if(el==null || el.substance==null)continue;
                if(packetCount135==0){
                    if(nativePackets!=null && nativePackets.Layer!=layer){nativePackets.Cleanup();nativePackets=null;}
                    if(nativePackets==null)nativePackets=new NativePackets136(layer);
                    nativePackets.Begin();
                }
                if(packetCount135>=7500)break;
                nativePackets.Add(line.Cell,line.Mass,el);packetCount135++;
            }
        }
    }
}
}