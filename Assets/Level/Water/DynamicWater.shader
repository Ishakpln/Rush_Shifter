Shader "ProjectShift/Dynamic Water"
{
    Properties
    {
        _RoundDrops ("Round droplets", Float) = 0
        [HideInInspector] _DepthShading ("Depth shading", Float) = 0
        [HideInInspector] _WaterSurfaceColor ("Surface color", Color) = (0.13, 0.55, 0.75, 0.35)
        [HideInInspector] _WaterDeepColor ("Deep color", Color) = (0.035, 0.2, 0.36, 0.6)
        [HideInInspector] _DepthTintDistance ("Depth tint distance", Float) = 4
        [HideInInspector] _DepthOpacity ("Depth opacity", Float) = 0.22
    }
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
            float _RoundDrops;
            float _DepthShading, _DepthTintDistance, _DepthOpacity;
            float4 _WaterSurfaceColor, _WaterDeepColor;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 depth : TEXCOORD1; float4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float2 depth : TEXCOORD1; float4 color : COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv; o.color = v.color;
                o.depth = v.depth;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float4 color = i.color;
                // Only DynamicWater enables this on its own renderer. Pool rims
                // and splash particles share the shader and retain vertex colors.
                if (_DepthShading > 0.5 && i.depth.y > 0.9999)
                {
                    float depth = max(0, i.depth.x);
                    float tint = 1 - exp(-2.302585 * depth / max(0.01, _DepthTintDistance));
                    color = lerp(_WaterSurfaceColor, _WaterDeepColor, tint);
                    color.a = 1 - (1 - saturate(color.a)) * exp(-depth * max(0, _DepthOpacity));
                }
                color.a *= lerp(1, 1 - smoothstep(0.35, 0.5, length(i.uv - 0.5)), saturate(_RoundDrops));
                return color;
            }
            ENDHLSL
        }
    }
}
