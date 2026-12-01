Shader "ProjectShift/UI/Garage Preview"
{
    Properties
    {
        [PerRendererData] _MainTex ("Preview", 2D) = "white" {}
        _MinV ("Pool foreground cutoff", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _MinV;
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
                clip(i.uv.y - _MinV);
                return tex2D(_MainTex, i.uv) * i.color;
            }
            ENDHLSL
        }
    }
}
