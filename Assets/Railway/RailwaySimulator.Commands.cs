using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        void RebuildBoard(){foreach(Transform child in boardRoot){child.gameObject.SetActive(false);Destroy(child.gameObject);}RailVisual.Board(boardRoot,Layout);}
        public void ResizeBoard(double widthMm,double depthMm)
        {
            CancelPlacement();if(!double.IsFinite(widthMm)||!double.IsFinite(depthMm)||widthMm<300||depthMm<300||widthMm>4500||depthMm>5500){Message="Garage board: width 300–4500 mm; depth 300–5500 mm.";return;}
            BeginEdit("Resize board");double w=Layout.widthMm,d=Layout.depthMm;Layout.widthMm=widthMm;Layout.depthMm=depthMm;
            if(Layout.tracks.Any(t=>!Layout.Fits(t))||Session.controllers.Any(c=>Math.Abs(c.position.x)+70>widthMm/2||Math.Abs(c.position.z)+50>depthMm/2))
            {Layout.widthMm=w;Layout.depthMm=d;editBefore=null;Message="Existing objects would extend beyond the board.";return;}
            RebuildBoard();FinishEdit();Message=$"Hardwood board: {widthMm:0.###} × {depthMm:0.###} × 12 mm. Legs: 1000 mm.";
        }
        public void Save()
        {
            CancelPlacement();EndControlEdit();try{LayoutPersistence.SaveAtomic(SavePath,LayoutPersistence.Serialize(Session));Message="Saved: "+SavePath;}catch(Exception e){Message="Save failed: "+e.Message;}
        }
        public void Load()
        {
            try
            {
                string json=File.ReadAllText(SavePath);var loaded=LayoutPersistence.Deserialize(json);CancelPlacement();BeginEdit("Load layout");
                Session=loaded;foreach(var c in Session.controllers)c.direction=TravelDirection.Off;selected.Clear();activeController=0;RebuildBoard();FinishEdit();Message="Layout loaded; controllers set to Off.";
            }
            catch(Exception e){Message="Load failed: "+e.Message;}
        }
        public void ExportCsv(){try{LayoutPersistence.SaveAtomic(CsvPath,LayoutPersistence.ConstructionCsv(Layout));Message="Exported: "+CsvPath;}catch(Exception e){Message="Export failed: "+e.Message;}}
        bool CanBuildDemo(double minimumWidth,double minimumDepth)
        {
            CancelPlacement();if(Layout.tracks.Count>0||Session.controllers.Count>0){Message="Demo requires an empty board. Existing work is preserved.";return false;}
            if(Layout.widthMm<minimumWidth||Layout.depthMm<minimumDepth){Message=$"Use a board at least {minimumWidth} × {minimumDepth} mm.";return false;}return true;
        }
        public void CreateDemo()
        {
            if(!CanBuildDemo(1000,1100))return;BeginEdit("Build starter circle");var spec=RailwayCatalogue.Track("r2-45");
            for(int i=0;i<8;i++){var t=new TrackModel(spec,new MmPoint(-438,0)+spec.Point(spec.LengthMm*i),i*Math.PI/4);Layout.tracks.Add(t);Layout.ConnectTouching(t);}
            Session.controllers.Add(new ControllerModel{position=new MmPoint(0,-Layout.depthMm/2+80),feeder=Layout.tracks[0]});
            Session.locomotives.Add(new LocomotiveModel{placed=true,cursor=new TrackCursor(Layout.tracks[0],100,1)});FinishEdit();hud.ShowTab("Power");Message="Starter circle ready. D / A / Space controls direction; ↑ / ↓ changes throttle.";
        }
        public void CreateShuntingDemo()
        {
            if(!CanBuildDemo(1700,1100))return;BeginEdit("Build shunting demo");MmPoint origin=new MmPoint(-335,438);double yaw=Math.PI/2;
            foreach(string id in new[]{"s335","s335","r2-45","r2-45","r2-45","r2-45","s335","s335","r2-45","r2-45","r2-45","r2-45"})
            {
                var spec=RailwayCatalogue.Track(id);var track=new TrackModel(spec,origin,yaw);Layout.tracks.Add(track);Layout.ConnectTouching(track);
                origin=track.Point(spec.LengthMm);yaw+=spec.angleDegrees*Math.PI/180;
            }
            var rail=Layout.tracks[0];var loco=new LocomotiveModel{placed=true,cursor=new TrackCursor(rail,230,1)};
            var open=new WagonModel("open-wagon"){placed=true,cursor=new TrackCursor(rail,135,1)};var van=new WagonModel("goods-van"){placed=true,cursor=new TrackCursor(rail,40,1)};
            Session.locomotives.Add(loco);Session.wagons.Add(open);Session.wagons.Add(van);
            CouplingSystem.TryCouple(Session,loco,0,open,1);CouplingSystem.TryCouple(Session,open,0,van,1);
            Session.ramps.Add(new UncouplingRampModel{cursor=new TrackCursor(rail,180,1),raised=false});
            Session.controllers.Add(new ControllerModel{position=new MmPoint(650,-Layout.depthMm/2+80),feeder=rail});
            FinishEdit();hud.ShowTab("Stock");Message="Shunting demo ready. Select ramp + U while stopped to release the loco; D pulls away, A pushes back.";
        }
    }
}
