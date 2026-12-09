using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Khung HUD liền với thẻ level ở giữa, vẽ trực tiếp để co giãn không méo sprite.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class LevelProgressRibbon : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Draw(vh, rect, 0f, new Color(0.12f, 0.08f, 0.2f, 1f), -3f);
            Draw(vh, rect, 0f, color, 0f);
            Draw(vh, rect, 3f, new Color(0.22f, 0.15f, 0.34f, 1f), 0f);
        }

        private static void Draw(VertexHelper vh, Rect rect, float inset, Color tint, float offsetY)
        {
            float x0=rect.xMin+inset, x1=rect.xMax-inset;
            float y0=rect.yMin+inset+offsetY, y1=rect.yMax-inset+offsetY;
            float shoulder=y0+(y1-y0)*0.64f, mid=(x0+x1)*0.5f;
            float tab=(x1-x0)*0.16f, bevel=8f;
            Vector2[] points={new Vector2(x0+bevel,y0),new Vector2(x1-bevel,y0),
                new Vector2(x1,y0+bevel),new Vector2(x1,shoulder-bevel),new Vector2(x1-bevel,shoulder),
                new Vector2(mid+tab,shoulder),new Vector2(mid+tab-20f,y1),
                new Vector2(mid-tab+20f,y1),new Vector2(mid-tab,shoulder),new Vector2(x0+bevel,shoulder),
                new Vector2(x0,shoulder-bevel),new Vector2(x0,y0+bevel)};
            int start=vh.currentVertCount;
            vh.AddVert(new Vector3(mid,(y0+shoulder)*0.5f),tint,Vector2.zero);
            foreach(var point in points) vh.AddVert(point,tint,Vector2.zero);
            for(int i=0;i<points.Length;i++) vh.AddTriangle(start,start+1+i,start+1+(i+1)%points.Length);
        }
    }
}
