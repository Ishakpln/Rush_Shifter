Shader "Hidden/ProjectShift/BackgroundComposite"
{
    Properties
    {
        _MainTex ("Gameplay and HUD", 2D) = "black" {}
        _BackgroundTex ("Fixed background", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _BackgroundTex;
            half4 frag(v2f_img input) : SV_Target
            {
                half4 foreground = tex2D(_MainTex, input.uv);
                half4 background = tex2D(_BackgroundTex, input.uv);
                return foreground + background * (1 - foreground.a);
            }
            ENDCG
        }
    }
}
