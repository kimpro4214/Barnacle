using UnityEngine;

namespace Barnacle.Harbor
{
    // TextMesh defaults to an overlay material. Physical signs must be occluded by walls and ships.
    internal sealed class WorldSignDepth : MonoBehaviour
    {
        private Material _material;
        private TextMesh _text;
        public static void Apply(TextMesh text)
        {
            if(text==null || text.font==null) return;
            var shader=Resources.Load<Shader>("MaritimeWorldSign");
            if(shader==null) return;
            var component=text.gameObject.AddComponent<WorldSignDepth>();
            component._text=text;
            component._material=new Material(shader);
            component._material.mainTexture=text.font.material.mainTexture;
            text.GetComponent<MeshRenderer>().sharedMaterial=component._material;
            Font.textureRebuilt+=component.OnFontRebuilt;
        }

        private void OnFontRebuilt(Font font)
        {
            if(_text!=null && _text.font==font && _material!=null) _material.mainTexture=font.material.mainTexture;
        }

        private void OnDestroy()
        {
            Font.textureRebuilt-=OnFontRebuilt;
            if(_material!=null) Destroy(_material);
        }
    }
}
