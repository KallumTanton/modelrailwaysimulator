using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ModelRailway.Editor
{
    public static class NamedLayoutStoreVerification
    {
        static int checks;
        static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}

        [MenuItem("Railway/Verify named layout saves")]
        public static void RunMenu()=>Debug.Log(RunAll());

        public static string RunAll()
        {
            checks=0;
            string tempRoot=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Temp"));
            string root=Path.Combine(tempRoot,"NamedLayoutStoreVerification-"+Guid.NewGuid().ToString("N"));
            string saves=Path.Combine(root,"SavedLayouts"),legacy=Path.Combine(root,"garage-layout.json");
            try
            {
                var store=new NamedLayoutStore(saves,legacy);
                var session=new LayoutSession();session.layout.widthMm=1800;session.layout.depthMm=1200;
                string original=LayoutPersistence.Serialize(session);
                Check(store.TryCreate("  Home layout  ",original,out var first,out var error),"First named save: "+error);
                Check(first.name=="Home layout"&&first.id!=NamedLayoutStore.LegacyId,"Name is trimmed and receives a stable save identity");
                Check(store.List().Count==1,"New save appears in the load list");
                Check(!store.TryCreate("home LAYOUT",original,out _,out error)&&error.Contains("already exists"),"Save names are unique without case sensitivity");
                Check(!store.TryCreate("   ",original,out _,out error),"Blank save names are rejected");
                Check(!store.TryCreate(new string('x',65),original,out _,out error),"Overlong save names are rejected");
                Check(store.TryLoad(first.id,out var loadedInfo,out string loaded,out error)&&loaded==original&&loadedInfo.name==first.name,"Named layout loads exact round-trip JSON");

                session.layout.widthMm=2200;string changed=LayoutPersistence.Serialize(session);
                Check(store.TryOverwrite(first.id,changed,out var updated,out error)&&updated.id==first.id,"Save overwrites the active identity");
                Check(store.List().Count==1,"Overwrite does not add another save");
                Check(store.TryLoad(first.id,out _,out loaded,out error)&&loaded==changed,"Overwritten layout is the current saved state");
                Check(store.TryCreate("Shunting plan",original,out var second,out error)&&second.id!=first.id,"Save As creates a separate identity");
                Check(store.List().Count==2,"Save As retains the previous layout");

                File.WriteAllText(legacy,original);
                Check(store.List().Any(x=>x.id==NamedLayoutStore.LegacyId&&x.isLegacy),"Existing unwrapped garage save remains available");
                Check(store.TryLoad(NamedLayoutStore.LegacyId,out var legacyInfo,out loaded,out error)&&loaded==original&&legacyInfo.isLegacy,"Legacy layout loads without migration loss");
                Check(store.TryOverwrite(NamedLayoutStore.LegacyId,changed,out updated,out error)&&updated.name=="Garage layout","Saving a loaded legacy layout names and overwrites that slot");
                Check(store.TryLoad(NamedLayoutStore.LegacyId,out _,out loaded,out error)&&loaded==changed,"Wrapped legacy slot reloads correctly");

                var history=new LayoutHistory();history.RecordWithSaveContext("Load saved layout","before","after","a","Alpha","b","Beta");
                Check(history.Undo()=="before"&&history.LastTransition.beforeSaveId=="a","Undo retains the previous active save identity");
                Check(history.Redo()=="after"&&history.LastTransition.afterSaveId=="b","Redo restores the loaded save identity");
                history=new LayoutHistory();history.RecordWithSaveContext("Load identical layout","same","same","a","Alpha","b","Beta");
                Check(history.Undo()=="same"&&history.LastTransition.beforeSaveName=="Alpha","Loading identical geometry still makes the save identity undoable");
                return "PASS: "+checks+" named layout persistence/history assertions.";
            }
            finally
            {
                string prefix=tempRoot.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
                string full=Path.GetFullPath(root);
                if(full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(full))Directory.Delete(full,true);
            }
        }
    }
}
