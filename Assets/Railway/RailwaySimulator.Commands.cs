using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace ModelRailway
{
    public sealed partial class RailwaySimulator
    {
        void RefreshRoom()
        {
            if(presentedRoom!=Layout.Room)
            {
                ClearGeometry(roomRoot);
                presentedRoom=Layout.Room;
                RailVisual.Room(roomRoot,presentedRoom);
                viewCamera.backgroundColor=presentedRoom==RoomDefinition.Garden?RailVisual.GardenSky:Palette.Floor;
            }
            roomRoot.localRotation=Quaternion.Euler(0,(float)(Layout.RoomYawRadians*180/Math.PI),0);
        }
        void RebuildBoard()
        {
            RefreshRoom();
            ClearGeometry(boardRoot);
            RailVisual.Board(boardRoot,Layout);
        }
        public void RotateRoom(bool clockwise)
        {
            double yaw=RoomDefinition.Rotate(Layout.RoomYawRadians,clockwise);
            if(!Layout.Room.FitsBoard(Layout.widthMm,Layout.depthMm,yaw))
            {
                Message="The board is too large for this room orientation. "+Layout.Room.BoardLimitsAt(yaw)+".";
                return;
            }
            CancelPlacement();EndControlEdit();BeginEdit("Rotate room");
            Layout.RoomYawRadians=yaw;
            RefreshRoom();FinishEdit();hud.ShowBoardDimensions();
            Message=Layout.Room.Name+" rotated.";
        }
        void ClearGeometry(Transform root)
        {
            foreach(Transform child in root){child.gameObject.SetActive(false);Destroy(child.gameObject);}
        }
        public void ResizeBoard(double widthMm,double depthMm)
        {
            CancelPlacement();if(!Layout.Room.FitsBoard(widthMm,depthMm,Layout.RoomYawRadians)){Message=Layout.Room.BoardLimitsAt(Layout.RoomYawRadians);return;}
            BeginEdit("Resize board");double w=Layout.widthMm,d=Layout.depthMm;Layout.widthMm=widthMm;Layout.depthMm=depthMm;
            if(Session.landscapes.Any(c=>!c.Fits(Layout))||Session.scenics.Any(s=>!ScenicSnapService.FitsBoard(s,Layout))||Layout.tracks.Any(t=>!Layout.Fits(t))||Session.controllers.Any(c=>Math.Abs(c.position.x)+70>widthMm/2||Math.Abs(c.position.z)+50>depthMm/2))
            {Layout.widthMm=w;Layout.depthMm=d;editBefore=null;Message="Existing objects would extend beyond the board.";return;}
            RebuildBoard();FinishEdit();Message=$"Hardwood board: {widthMm:0.###} × {depthMm:0.###} × 12 mm. Legs: 1000 mm.";
        }
        public void SetFittingLimits(double jointMm, double circuitMm)
        {
            if(!double.IsFinite(jointMm)||!double.IsFinite(circuitMm)||jointMm<0||circuitMm<0){Message="Fitting limits must be finite, non-negative millimetres.";return;}
            CancelPlacement();BeginEdit("Change track fitting limits");var old=Layout.fitting.defaultProfile;
            var profile=old.Copy();profile.longitudinalAdjustmentPerJointMm=jointMm;profile.maximumCircuitAdjustmentMm=circuitMm;Layout.fitting.defaultProfile=profile;
            if(!TrackFitting.Validate(Layout,out string error)){Layout.fitting.defaultProfile=old;editBefore=null;Message="Limits unchanged: "+error;hud.ShowFittingLimits();return;}
            FinishEdit();hud.ShowFittingLimits();Message="Default fitting limits updated. Existing joint adjustments are preserved.";
        }
        public void Save()
        {
            CancelPlacement();EndControlEdit();
            if(string.IsNullOrEmpty(activeSaveId)){BeginSaveAs();return;}
            TrySaveActive();
        }
        internal bool TrySaveActive()
        {
            try
            {
                if(!SaveStore.TryOverwrite(activeSaveId,LayoutPersistence.Serialize(Session),out var saved,out string error))
                {Message=error??"Save failed.";return false;}
                activeSaveName=saved.name;hud.RefreshActiveSaveName();Message="Saved layout: "+activeSaveName+".";return true;
            }
            catch(Exception e){Message="Save failed: "+e.Message;return false;}
        }
        public void BeginSaveAs(){PrepareForModal();hud.OpenSaveNameDialog();}
        public bool CreateNamedSave(string name)
        {
            try
            {
                if(!SaveStore.TryCreate(name,LayoutPersistence.Serialize(Session),out var saved,out string error))
                {Message=error??"Could not create the saved layout.";return false;}
                activeSaveId=saved.id;activeSaveName=saved.name;hud.RefreshActiveSaveName();Message="Saved new layout: "+activeSaveName+".";return true;
            }
            catch(Exception e){Message="Save failed: "+e.Message;return false;}
        }
        public void Load()
        {
            hud.OpenPauseLoad();
        }
        public bool LoadNamedSave(string id)
        {
            try
            {
                if(!WorkshopLaunch.TryReadSave(id,out var loaded,out var saved,out string error)){Message="Load failed: "+(error??"Saved layout could not be read.");return false;}
                PrepareForModal();BeginEdit("Load saved layout: "+saved.name,true);
                Session=loaded;selected.Clear();activeController=0;activeJob=null;RebuildBoard();ResetCamera();
                activeSaveId=saved.id;activeSaveName=saved.name;FinishEdit();hud.ShowBoardDimensions();hud.RefreshActiveSaveName();Message="Loaded layout: "+activeSaveName+". Controllers are Off.";return true;
            }
            catch(Exception e){Message="Load failed: "+e.Message;return false;}
        }
        public bool StartOperatingJob(string id)
        {
            try
            {
                var definition=OperatingJobCatalogue.Find(id);
                if(definition==null)throw new InvalidOperationException("This operating job is unavailable.");
                var loaded=LayoutPersistence.Deserialize(definition.layoutJson);
                foreach(var controller in loaded.controllers)controller.direction=TravelDirection.Off;
                PrepareForModal();BeginEdit("Start job: "+definition.title,true);
                Session=loaded;activeSaveId=null;activeSaveName=null;selected.Clear();primarySelection=null;activeController=0;
                activeJob=new OperatingJobProgress(definition,Session);RebuildBoard();ResetCamera();FinishEdit();hud.ShowBoardDimensions();hud.RefreshActiveSaveName();hud.ShowTab("Jobs");
                Message="Job ready: "+definition.title+". Follow the current instruction in Jobs.";return true;
            }
            catch(Exception e){Message="Could not start the job: "+e.Message;return false;}
        }
        public void ExportCsv(){try{LayoutPersistence.SaveAtomic(CsvPath,LayoutPersistence.ConstructionCsv(Layout));PlanningDeliverables.Export(Session,Path.Combine(Path.GetDirectoryName(CsvPath),"layout-planning.csv"));Message="Exported tracks, planning, measurements, scenics and advisories: "+Path.GetDirectoryName(CsvPath);}catch(Exception e){Message="Export failed: "+e.Message;}}
        public void PrepareForModal()
        {
            CancelPlacement();EndControlEdit();pendingDrag=null;connecting=false;
        }
        public bool CreateTemplate(string id,bool replaceExisting=true)
        {
            var template=LayoutTemplates.Find(id);
            if(template==null){Message="Unknown layout template.";return false;}
            PrepareForModal();
            if(!replaceExisting&&(Layout.tracks.Count>0||Session.controllers.Count>0||Session.Stock.Any()||Session.ramps.Count>0||Session.scenics.Count>0||Session.landscapes.Count>0))
            {Message="Demo requires an empty board. Open Room > Templates to replace the layout with undo.";return false;}
            try
            {
                double width=Math.Max(Layout.widthMm,template.minimumWidthMm),depth=Math.Max(Layout.depthMm,template.minimumDepthMm);
                var created=LayoutTemplates.Build(id,width,depth,Layout.Room,Layout.RoomYawRadians);
                created.layout.fitting=Layout.fitting;
                BeginEdit("Load template: "+template.label);
                bool resize=width!=Layout.widthMm||depth!=Layout.depthMm;
                Session=created;selected.Clear();primarySelection=null;activeController=0;
                var point=Layout.tracks.FirstOrDefault(t=>t.spec.IsPoint);
                if(point!=null){selected.Add(point.id);primarySelection=point.id;}
                if(resize)RebuildBoard();FinishEdit();hud.ShowBoardDimensions();
                hud.ShowTab(point!=null?"Track":id=="shunting-oval"?"Stock":"Power");
                if(point!=null)hud.SetCatalogueFilter("Point");
                Message=template.label+" ready. "+(point!=null?"Select a point + U to switch; clear stock first. ":"")+"D / A / Space controls direction; arrows adjust throttle. Ctrl+Z restores the previous layout.";
                return true;
            }
            catch(Exception e){Message="Template could not be loaded: "+e.Message;return false;}
        }
        public void CreateDemo()=>CreateTemplate("starter-circle",false);
        public void CreateTurnoutDemo()=>CreateTemplate("turnout-junction",false);
        public void CreateShuntingDemo()=>CreateTemplate("shunting-oval",false);
    }
}
