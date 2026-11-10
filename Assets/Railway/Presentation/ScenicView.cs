using UnityEngine;

namespace ModelRailway
{
    public sealed class ScenicView : MonoBehaviour
    {
        public ScenicModel Model { get; private set; }
        GameObject highlight; Renderer highlightRenderer;
        public void Rebind(ScenicModel model) { Model=model; Present(false); }
        public void Build(ScenicModel model)
        {
            Model=model;
            var d=model.Definition;
            float w=(float)(d.widthMm/1000), h=(float)(d.heightMm/1000), l=(float)(d.lengthMm/1000);
            Color foliage=new Color(0.27f,0.39f,0.25f), wood=new Color(0.42f,0.28f,0.17f), roof=new Color(0.29f,0.25f,0.21f);
            switch(d.visualKind)
            {
                case "tree":
                    RailVisual.Shape("Tree trunk",transform,new Vector3(0,h*.27f,0),new Vector3(w*.16f,h*.55f,w*.16f),wood,collider:true);
                    RailVisual.Shape("Tree crown",transform,new Vector3(0,h*.68f,0),new Vector3(w,h*.66f,l),foliage,collider:true);break;
                case "pine":
                    RailVisual.Shape("Tree trunk",transform,new Vector3(0,h*.3f,0),new Vector3(w*.16f,h*.6f,w*.16f),wood,collider:true);
                    RailVisual.Shape("Tree crown",transform,new Vector3(0,h*.68f,0),new Vector3(w,h*.7f,l),foliage,collider:true);break;
                case "bush": case "hedge":
                    RailVisual.Shape("Foliage",transform,new Vector3(0,h*.48f,0),new Vector3(w,h,l),foliage,collider:true);break;
                case "person":
                    RailVisual.Shape("Figure body",transform,new Vector3(0,h*.54f,0),new Vector3(w*.48f,h*.55f,l*.48f),Palette.Accent,collider:true);
                    RailVisual.Shape("Figure head",transform,new Vector3(0,h*.88f,0),new Vector3(w*.52f,h*.24f,l*.52f),Palette.Paper,collider:true);break;
                case "platform-ramp":
                    RailVisual.Shape("Sloped platform base",transform,new Vector3(0,h*.16f,0),new Vector3(w,h*.32f,l),Palette.Paper,collider:true);
                    var slope=RailVisual.Shape("Platform end slope",transform,new Vector3(0,h*.66f,l*.08f),new Vector3(w,h*.12f,l*.82f),Palette.Paper,collider:true);
                    slope.transform.localRotation=Quaternion.Euler(-12,0,0);
                    RailVisual.Shape("Platform edge",transform,new Vector3(0,h*.2f,-l*.48f),new Vector3(w*1.04f,h*.35f,.012f),Palette.Muted);break;
                case "platform":
                    RailVisual.Shape("Platform",transform,new Vector3(0,h*.38f,0),new Vector3(w,h*.76f,l),Palette.Paper,collider:true);
                    RailVisual.Shape("Platform edge",transform,new Vector3(0,h*.2f,-l*.48f),new Vector3(w*1.04f,h*.35f,.012f),Palette.Muted);break;
                case "shed": case "building": case "shelter":
                    RailVisual.Shape("Building walls",transform,new Vector3(0,h*.42f,0),new Vector3(w,h*.8f,l),wood,collider:true);
                    RailVisual.Shape("Building roof",transform,new Vector3(0,h*.88f,0),new Vector3(w*1.12f,h*.18f,l*1.1f),roof,collider:true);break;
                case "tower":
                    RailVisual.Shape("Tower legs",transform,new Vector3(0,h*.48f,0),new Vector3(w*.72f,h*.85f,l*.72f),wood,collider:true);
                    RailVisual.Shape("Tower tank",transform,new Vector3(0,h*.83f,0),new Vector3(w,h*.32f,l),Palette.Muted,collider:true);break;
                case "box":
                    RailVisual.Shape("Store box",transform,new Vector3(0,h*.5f,0),new Vector3(w,h,l),wood,collider:true);break;
                default:
                    RailVisual.Shape("Trackside pump",transform,new Vector3(0,h*.48f,0),new Vector3(w,h,l),Palette.Accent,collider:true);break;
            }
            highlight=RailVisual.Shape("Selected scenic",transform,new Vector3(0,.002f,0),new Vector3(w*1.12f,.004f,l*1.12f),Palette.Accent);
            highlightRenderer=highlight.GetComponent<Renderer>();
            Present(false);
        }
        public void Preview(MmPoint p,bool valid)
        { transform.position=p.Render(RailVisual.BoardTop); highlight.SetActive(!valid); highlightRenderer.sharedMaterial=RailVisual.Material(valid?Palette.Accent:Palette.Fault); }
        public void Present(bool selected)
        {
            if(Model==null)return;
            transform.position=Model.Position.Render(RailVisual.BoardTop);
            transform.rotation=Quaternion.Euler(0,(float)(Model.yawRadians*180/Mathf.PI),0);
            if(highlight)highlight.SetActive(selected);
        }
    }
}
