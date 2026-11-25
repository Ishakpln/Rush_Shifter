Shader "ProjectShift/Vehicle Paper"
{
    Properties
    {
        _MainTex ("Vehicle", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Premultiplied ("Captured texture", Float) = 0
        _PaperBackfaces ("Paper back faces", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Color;
            float _Premultiplied, _PaperBackfaces;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            float4 frag(Output i, float facing : VFACE) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv);
                float3 rgb = lerp(tex.rgb * tex.a, tex.rgb, _Premultiplied);
                rgb = lerp(rgb, float3(0.87,0.85,0.8) * tex.a, facing < 0 ? _PaperBackfaces : 0);
                return float4(rgb * _Color.rgb * _Color.a * i.color.rgb, tex.a * _Color.a);
            }
            ENDHLSL
        }
    }
}
