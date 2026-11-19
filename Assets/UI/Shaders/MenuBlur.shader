Shader "Hidden/RushShifter/MenuBlur"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        float _BlurRadius;
        half4 Blur(float2 uv, float2 direction)
        {
            float2 offset = direction * _MainTex_TexelSize.xy * _BlurRadius;
            half4 result = tex2D(_MainTex, uv) * 0.227027;
            result += tex2D(_MainTex, uv + offset * 1.384615) * 0.316216;
            result += tex2D(_MainTex, uv - offset * 1.384615) * 0.316216;
            result += tex2D(_MainTex, uv + offset * 3.230769) * 0.070270;
            result += tex2D(_MainTex, uv - offset * 3.230769) * 0.070270;
            // The snapshot covers the live scene; transparent camera clears must not show sharp geometry through it.
            result.a = 1;
            return result;
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img input) : SV_Target { return Blur(input.uv, float2(1, 0)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img input) : SV_Target { return Blur(input.uv, float2(0, 1)); }
            ENDCG
        }
    }
}
