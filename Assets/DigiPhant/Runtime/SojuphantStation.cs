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
        static readonly int Drain = Shader.PropertyToID("_Drain");
        static readonly int SipRipple = Shader.PropertyToID("_SipRipple");
        static readonly int SipPoint = Shader.PropertyToID("_SipPoint");
        Vector3 fullLiquidPosition, fullLiquidScale;
        Renderer liquidRenderer;
        Material runtimeLiquid;
        MaterialPropertyBlock liquidProperties;
        float drainDelay;
        float liquidLevel = 1;
        bool initialized;
        int lastVisualState = -1;
        public bool Consumed { get; private set; }
        internal const string WellBarrierName = "Well collision ring";
        const float WellWallRadius = 1.31f;

        void Awake() => InitializeVisuals();

        void InitializeVisuals()
        {
            if (initialized) return;
            initialized = true;
            if (liquid)
            {
                fullLiquidPosition = liquid.localPosition;
                fullLiquidScale = liquid.localScale;
                liquidRenderer = liquid.GetComponent<Renderer>();
            }
            tint = new MaterialPropertyBlock();
        }

        public float DistanceSquared(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            return offset.x * offset.x + offset.z * offset.z;
        }

        internal Vector3 SipPointFor(Vector3 visitor)
        {
            Vector3 away = visitor - transform.position;
            away.y = 0;
            Vector3 target = liquid ? liquid.position : transform.position + Vector3.up * .46f;
            return target + away.normalized * .87f + Vector3.up * .035f;
        }

        internal void EnsureWellBarrier()
        {
            if (transform.Find(WellBarrierName)) return;
            var ring = new GameObject(WellBarrierName);
            ring.transform.SetParent(transform, false);
            ring.layer = gameObject.layer;
            const int panels = 16;
            float chord = 2f * WellWallRadius * Mathf.Sin(Mathf.PI / panels);
            for (int i = 0; i < panels; i++)
            {
                var panel = new GameObject($"Well wall {i + 1:00}");
                panel.transform.SetParent(ring.transform, false);
                panel.layer = gameObject.layer;
                var orientation = Quaternion.Euler(0, i * (360f / panels), 0);
                panel.transform.SetLocalPositionAndRotation(
                    orientation * Vector3.forward * WellWallRadius + Vector3.up * .32f, orientation);
                panel.AddComponent<BoxCollider>().size = new Vector3(chord + .035f, .64f, .20f);
            }
        }

        internal void EnableServingEffects()
        {
            InitializeVisuals();
            if (!liquidRenderer || !liquidRenderer.sharedMaterial || liquidRenderer.sharedMaterial.HasProperty(Drain)) return;
            var shader = Shader.Find("DigiPhant/Festival Liquid");
            if (!shader) return;
            var source = liquidRenderer.sharedMaterial;
            runtimeLiquid = new Material(shader) { name = source.name + " · serving surface" };
            runtimeLiquid.SetColor("_Tint", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : accent);
            liquidRenderer.sharedMaterial = runtimeLiquid;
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

        internal void BeginDrain(Vector3 point)
        {
            drainDelay = .40f;
            if (!liquidRenderer) return;
            liquidProperties ??= new MaterialPropertyBlock();
            liquidProperties.SetVector(SipPoint, point);
            liquidProperties.SetFloat(SipRipple, 1);
            liquidRenderer.SetPropertyBlock(liquidProperties);
        }

        internal void ResetStation()
        {
            InitializeVisuals();
            Consumed = false;
            liquidLevel = 1;
            drainDelay = 0;
            if (liquid)
            {
                liquid.gameObject.SetActive(true);
                liquid.localPosition = fullLiquidPosition;
                liquid.localScale = fullLiquidScale;
                if (liquidRenderer) liquidRenderer.SetPropertyBlock(null);
            }
            SetVisualState(false, false);
        }

        void LateUpdate()
        {
            AdvanceLiquid(Time.deltaTime);
            var camera = Camera.main;
            if (sign && camera)
            {
                Vector3 away = sign.position - camera.transform.position;
                away.y = 0;
                if (away.sqrMagnitude > .001f) sign.rotation = Quaternion.LookRotation(away);
            }
        }

        internal void AdvanceLiquid(float dt)
        {
            if (!liquid || !Consumed || liquidLevel <= 0) return;
            if (drainDelay > 0)
            {
                drainDelay -= dt;
                if (drainDelay > 0) return;
                dt = -drainDelay;
            }
            liquidLevel = Mathf.MoveTowards(liquidLevel, 0, dt * .88f);
            liquid.localPosition = fullLiquidPosition - Vector3.up * ((1 - liquidLevel) * .34f);
            float width = Mathf.Lerp(.76f, 1, liquidLevel);
            liquid.localScale = Vector3.Scale(fullLiquidScale, new Vector3(width, 1, width));
            if (liquidRenderer)
            {
                liquidProperties ??= new MaterialPropertyBlock();
                liquidProperties.SetFloat(Drain, 1 - liquidLevel);
                liquidProperties.SetFloat(SipRipple, liquidLevel);
                liquidRenderer.SetPropertyBlock(liquidProperties);
            }
            if (liquidLevel == 0) liquid.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (runtimeLiquid) Destroy(runtimeLiquid);
        }
    }
}
