using UnityEngine;

namespace DigiPhant
{
    public sealed class SojuphantStation : MonoBehaviour
    {
        public string stationId, beverage, korean;
        [Min(.5f)] public float radius = 5.2f;
        public Color accent = Color.white;
        public Transform liquid, sign;
        public Renderer indicator;
        public TextMesh signText;
        public Renderer signArtwork;
        public Texture2D servedSign;
        public Vector3 practiceOffset;

        MaterialPropertyBlock tint;
        MaterialPropertyBlock signProperties;
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        Vector3 fullLiquidPosition;
        float liquidLevel = 1;
        bool initialized;
        int lastVisualState = -1;
        public bool Consumed { get; private set; }

        void Awake() => InitializeVisuals();

        void InitializeVisuals()
        {
            if (initialized) return;
            initialized = true;
            if (liquid) fullLiquidPosition = liquid.localPosition;
            tint = new MaterialPropertyBlock();
        }

        public float DistanceSquared(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            return offset.x * offset.x + offset.z * offset.z;
        }

        internal void ConfigureFont(Font font)
        {
            if (!signText || !font) return;
            signText.font = font;
            signText.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        internal void SetVisualState(bool nearby, bool ready)
        {
            InitializeVisuals();
            int state = Consumed ? 3 : ready ? 2 : nearby ? 1 : 0;
            if (state == lastVisualState) return;
            lastVisualState = state;
            if (indicator)
            {
                Color color = Consumed ? new Color(.35f, .76f, .50f)
                    : ready ? Color.Lerp(accent, Color.white, .48f) : nearby ? accent : accent * .65f;
                tint.SetColor("_BaseColor", color);
                indicator.SetPropertyBlock(tint);
            }
            if (signArtwork && servedSign)
            {
                if (Consumed)
                {
                    signProperties ??= new MaterialPropertyBlock();
                    signProperties.SetTexture(BaseMap, servedSign);
                    signArtwork.SetPropertyBlock(signProperties);
                }
                else signArtwork.SetPropertyBlock(null);
            }
            else if (signText) signText.text = beverage.ToUpperInvariant() + (Consumed ? "\nSERVED" : "");
        }

        internal bool Consume()
        {
            if (Consumed) return false;
            Consumed = true;
            SetVisualState(true, false);
            return true;
        }

        internal void ResetStation()
        {
            InitializeVisuals();
            Consumed = false;
            liquidLevel = 1;
            if (liquid)
            {
                liquid.gameObject.SetActive(true);
                liquid.localPosition = fullLiquidPosition;
            }
            SetVisualState(false, false);
        }

        void LateUpdate()
        {
            if (liquid && Consumed && liquidLevel > 0)
            {
                liquidLevel = Mathf.MoveTowards(liquidLevel, 0, Time.deltaTime * 2.2f);
                liquid.localPosition = fullLiquidPosition - Vector3.up * ((1 - liquidLevel) * .27f);
                if (liquidLevel == 0) liquid.gameObject.SetActive(false);
            }
            var camera = Camera.main;
            if (sign && camera)
            {
                Vector3 away = sign.position - camera.transform.position;
                away.y = 0;
                if (away.sqrMagnitude > .001f) sign.rotation = Quaternion.LookRotation(away);
            }
        }
    }
}
