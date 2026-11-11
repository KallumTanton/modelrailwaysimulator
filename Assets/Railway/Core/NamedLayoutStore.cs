using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ModelRailway
{
    public sealed class NamedLayoutSummary
    {
        public readonly string id, name, savedAtUtc, error;
        public readonly bool isLegacy, available;

        public NamedLayoutSummary(string id, string name, string savedAtUtc, bool isLegacy = false, bool available = true, string error = null)
        { this.id=id; this.name=name; this.savedAtUtc=savedAtUtc; this.isLegacy=isLegacy; this.available=available; this.error=error; }
    }

    // Named files wrap the authoritative layout JSON without changing its schema or precision.
    public sealed class NamedLayoutStore
    {
        const int FormatVersion = 1;
        public const string LegacyId = "legacy";
        readonly string directory, legacyPath;

        [DataContract]
        sealed class SaveFile
        {
            [DataMember(Order=0)] public int formatVersion;
            [DataMember(Order=1)] public string id;
            [DataMember(Order=2)] public string name;
            [DataMember(Order=3)] public string savedAtUtc;
            [DataMember(Order=4)] public string layoutJson;
        }

        public NamedLayoutStore(string directory, string legacyPath)
        { this.directory=Path.GetFullPath(directory); this.legacyPath=Path.GetFullPath(legacyPath); }

        public IReadOnlyList<NamedLayoutSummary> List()
        {
            var result=new List<NamedLayoutSummary>();
            if(Directory.Exists(directory))
            foreach(var path in Directory.GetFiles(directory,"*.json"))
            {
                string id=Path.GetFileNameWithoutExtension(path);
                if(!Guid.TryParseExact(id,"N",out _))continue;
                if(TryReadFile(path,id,out var file,out string error))
                    result.Add(Summary(file));
                else result.Add(new NamedLayoutSummary(id,"Unreadable layout",File.GetLastWriteTimeUtc(path).ToString("O",CultureInfo.InvariantCulture),available:false,error:error));
            }

            if(File.Exists(legacyPath))
            {
                string text=File.ReadAllText(legacyPath);
                if(TryReadEnvelope(text,out var file)&&file.id==LegacyId)result.Add(Summary(file));
                else
                {
                    try
                    {
                        LayoutPersistence.Deserialize(text);
                        result.Add(new NamedLayoutSummary(LegacyId,"Garage layout",File.GetLastWriteTimeUtc(legacyPath).ToString("O",CultureInfo.InvariantCulture),isLegacy:true));
                    }
                    catch(Exception e)
                    { result.Add(new NamedLayoutSummary(LegacyId,"Unreadable garage layout",File.GetLastWriteTimeUtc(legacyPath).ToString("O",CultureInfo.InvariantCulture),isLegacy:true,available:false,error:e.Message)); }
                }
            }
            return result.OrderBy(x=>x.name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.savedAtUtc,StringComparer.Ordinal).ToArray();
        }

        public bool TryCreate(string name,string layoutJson,out NamedLayoutSummary created,out string error)
        {
            created=null;error=ValidateName(name);
            if(error!=null)return false;
            name=name.Trim();
            if(List().Any(x=>x.available&&string.Equals(x.name,name,StringComparison.OrdinalIgnoreCase)))
            { error="A saved layout with that name already exists."; return false; }
            var file=new SaveFile{formatVersion=FormatVersion,id=Guid.NewGuid().ToString("N"),name=name,savedAtUtc=DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture),layoutJson=layoutJson};
            if(!Write(file,out error))return false;
            created=Summary(file);return true;
        }

        public bool TryOverwrite(string id,string layoutJson,out NamedLayoutSummary updated,out string error)
        {
            updated=null;error=null;
            if(!TryLoad(id,out var current,out _,out error))return false;
            if(!current.available){error=current.error??"This saved layout cannot be read.";return false;}
            if(!TryReadById(id,out var file,out error))return false;
            file.layoutJson=layoutJson;
            file.savedAtUtc=DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture);
            if(!Write(file,out error))return false;
            updated=Summary(file);return true;
        }

        public bool TryLoad(string id,out NamedLayoutSummary summary,out string layoutJson,out string error)
        {
            summary=null;layoutJson=null;error=null;
            if(id==LegacyId)
            {
                if(!File.Exists(legacyPath)){error="The legacy garage layout no longer exists.";return false;}
                string text=File.ReadAllText(legacyPath);
                if(TryReadEnvelope(text,out var envelope)&&envelope.id==LegacyId)
                { summary=Summary(envelope);layoutJson=envelope.layoutJson; }
                else
                { summary=new NamedLayoutSummary(LegacyId,"Garage layout",File.GetLastWriteTimeUtc(legacyPath).ToString("O",CultureInfo.InvariantCulture),isLegacy:true);layoutJson=text; }
            }
            else
            {
                if(!Guid.TryParseExact(id,"N",out _)){error="Invalid saved layout identity.";return false;}
                string path=Path.Combine(directory,id+".json");
                if(!TryReadFile(path,id,out var file,out error))return false;
                summary=Summary(file);layoutJson=file.layoutJson;
            }
            if(!summary.available){error=summary.error??"This saved layout cannot be read.";return false;}
            try{LayoutPersistence.Deserialize(layoutJson);}
            catch(Exception e){error="Saved layout data is invalid: "+e.Message;return false;}
            return true;
        }

        static string ValidateName(string name)
        {
            if(string.IsNullOrWhiteSpace(name))return "Enter a name for this layout.";
            string trimmed=name.Trim();
            if(trimmed.Length>64)return "Layout names can be at most 64 characters.";
            if(trimmed.Any(char.IsControl))return "Layout names cannot contain control characters.";
            return null;
        }

        bool TryReadById(string id,out SaveFile file,out string error)
        {
            file=null;error=null;
            if(id==LegacyId)
            {
                if(!File.Exists(legacyPath)){error="The garage layout no longer exists.";return false;}
                string text=File.ReadAllText(legacyPath);
                if(TryReadEnvelope(text,out file)&&file.id==LegacyId)return true;
                try
                {
                    LayoutPersistence.Deserialize(text);
                    file=new SaveFile{formatVersion=FormatVersion,id=LegacyId,name="Garage layout",savedAtUtc=File.GetLastWriteTimeUtc(legacyPath).ToString("O",CultureInfo.InvariantCulture),layoutJson=text};
                    return true;
                }
                catch(Exception e){error=e.Message;return false;}
            }
            if(!Guid.TryParseExact(id,"N",out _)){error="Invalid saved layout identity.";return false;}
            return TryReadFile(Path.Combine(directory,id+".json"),id,out file,out error);
        }

        bool Write(SaveFile file,out string error)
        {
            error=null;
            string path=file.id==LegacyId?legacyPath:Path.Combine(directory,file.id+".json");
            try
            {
                var serializer=new DataContractJsonSerializer(typeof(SaveFile));
                using(var stream=new MemoryStream())
                {
                    serializer.WriteObject(stream,file);
                    LayoutPersistence.SaveAtomic(path,Encoding.UTF8.GetString(stream.ToArray()));
                }
                return true;
            }
            catch(Exception e){error="Save failed: "+e.Message;return false;}
        }

        static bool TryReadFile(string path,string expectedId,out SaveFile file,out string error)
        {
            file=null;error=null;
            if(!File.Exists(path)){error="Saved layout file not found.";return false;}
            try
            {
                if(!TryReadEnvelope(File.ReadAllText(path),out file)||file.id!=expectedId)
                {file=null;error="Saved layout file has an invalid format or identity.";return false;}
                return true;
            }
            catch(Exception e){file=null;error=e.Message;return false;}
        }

        static bool TryReadEnvelope(string text,out SaveFile file)
        {
            file=null;
            try
            {
                var serializer=new DataContractJsonSerializer(typeof(SaveFile));
                using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(text??"")))file=serializer.ReadObject(stream) as SaveFile;
                return file!=null&&file.formatVersion==FormatVersion&&!string.IsNullOrWhiteSpace(file.id)&&!string.IsNullOrWhiteSpace(file.name)&&!string.IsNullOrEmpty(file.layoutJson);
            }
            catch{return false;}
        }

        static NamedLayoutSummary Summary(SaveFile file)=>new NamedLayoutSummary(file.id,file.name,file.savedAtUtc,file.id==LegacyId);
    }
}
