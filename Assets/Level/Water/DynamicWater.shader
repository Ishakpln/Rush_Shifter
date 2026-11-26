Shader "ProjectShift/Dynamic Water"
{
    Properties { _RoundDrops ("Round droplets", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _RoundDrops;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv; o.color = v.color;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float4 color = i.color;
                color.a *= lerp(1, 1 - smoothstep(0.35, 0.5, length(i.uv - 0.5)), saturate(_RoundDrops));
                return color;
            }
            ENDHLSL
        }
    }
}
