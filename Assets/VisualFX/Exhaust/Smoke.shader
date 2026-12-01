Shader "ProjectShift/Exhaust Smoke"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Output vert(Input v)
            {
                Output o; o.position = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o;
            }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 a = floor(p), t = frac(p); t = t * t * (3 - 2 * t);
                return lerp(lerp(hash(a), hash(a + float2(1,0)), t.x),
                    lerp(hash(a + float2(0,1)), hash(a + 1), t.x), t.y);
            }
            float4 frag(Output i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float cloud = noise(i.uv * 5) * 0.65 + noise(i.uv * 11) * 0.35;
                float alpha = (1 - smoothstep(0.12, 0.5, length(p) + (cloud - 0.5) * 0.12)) * (0.55 + 0.45 * cloud);
                return float4(i.color.rgb, i.color.a * alpha);
            }
            ENDHLSL
        }
    }
}
