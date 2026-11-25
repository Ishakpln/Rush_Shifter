Shader "ProjectShift/Vehicle Fragments"
{
    Properties
    {
        _MainTex ("Source vehicle", 2D) = "white" {}
        _TargetTex ("Target vehicle", 2D) = "white" {}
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
            sampler2D _MainTex, _TargetTex;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float blend : TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.blend = v.color.a;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                // Both captures already contain premultiplied alpha.
                return lerp(tex2D(_MainTex, i.uv), tex2D(_TargetTex, i.uv), i.blend);
            }
            ENDHLSL
        }
    }
}
