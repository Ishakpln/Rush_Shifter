Shader "ProjectShift/Vehicle Horizontal Collapse"
{
    Properties
    {
        _MainTex ("Captured vehicle", 2D) = "white" {}
        _Visible ("Visible width", Range(0, 1)) = 1
        _PictureSize ("World size", Vector) = (4,2,0,0)
        [HDR] _EdgeColor ("Cut color", Color) = (0.08,0.8,1,1)
        _EdgeGlow ("Cut brightness", Float) = 6
        _EdgeWidth ("Cut width", Float) = 0.045
        _Jaggedness ("Cut irregularity", Float) = 0.04
        _CutPhase ("Cut flicker phase", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        // VehicleSnapshot already contains premultiplied color.
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _PictureSize, _EdgeColor;
            float _Visible, _EdgeGlow, _EdgeWidth, _Jaggedness, _CutPhase;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(Input input)
            {
                Output output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }
            float Jagged(float v, float side)
            {
                return abs(frac(v * 9 + side * 0.37 + _CutPhase) * 2 - 1) * 2 - 1;
            }
            float4 frag(Output input) : SV_Target
            {
                clip(_Visible - 0.00001);
                float4 color = tex2D(_MainTex, input.uv);
                if (_Visible >= 0.99999) return color;
                float halfWidth = _PictureSize.x * _Visible * 0.5;
                float amplitude = min(max(0, _Jaggedness), min(halfWidth * 0.45, _PictureSize.x * (1 - _Visible) * 0.5));
                float left = -halfWidth + Jagged(input.uv.y, 0) * amplitude;
                float right = halfWidth + Jagged(input.uv.y, 1) * amplitude;
                float x = (input.uv.x - 0.5) * _PictureSize.x;
                float distance = min(x - left, right - x);
                clip(distance);
                float edge = 1 - smoothstep(0, max(0.001, _EdgeWidth), distance);
                float fade = saturate(min(_Visible, 1 - _Visible) * 100);
                color.rgb = lerp(color.rgb, _EdgeColor.rgb * max(0, _EdgeGlow) * color.a, edge * fade);
                return color;
            }
            ENDHLSL
        }
    }
}
