Shader "CustomRenderTexture/Painter"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex("InputTex", 2D) = "white" {}
        _BrushPos ("Brush Position", Vector) = (-1,-1,0,0)
        _BrushStart ("Stroke Start", Vector) = (-1,-1,0,0)
        _BrushColor ("Brush Color", Color) = (1,1,1,1)
        _BrushSize ("Brush Size", Float) = 0.02
        __BrushHardness ("Brush Hardness", Float) = 0.7
     }

     SubShader
     {
        Blend One Zero

        Pass
        {
            Name "New Custom Render Texture"

            CGPROGRAM
            #include "UnityCustomRenderTexture.cginc"
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment frag
            #pragma target 3.0

            float4      _Color;
            sampler2D   _MainTex;

            float4      _BrushPos;
            float4      _BrushColor;
            float       _BrushSize;
            float       _BrushHardness;

            float4 frag(v2f_customrendertexture IN) : SV_Target
            {
                float2 uv = IN.globalTexcoord.xy;
                float4 color = tex2D(_SelfTexture2D, uv) * _Color;
                float dist = distance(uv, _BrushPos.xy);
                float brushMask = 1.0 - smoothstep(_BrushSize * _BrushHardness, _BrushSize, dist);
                return lerp(color, _BrushColor, brushMask * _BrushColor.a);
            }
            ENDCG
        }
        Pass
        {
            Name "Continuous Stroke"
            ZTest Always
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment stroke
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _BrushColor;
            float4 _BrushStart;
            float4 _BrushPos;
            float _BrushSize;

            float4 stroke(v2f_img input) : SV_Target
            {
                float2 scale = float2(_MainTex_TexelSize.z / _MainTex_TexelSize.w, 1);
                float2 segment = (_BrushPos.xy - _BrushStart.xy) * scale;
                float2 offset = (input.uv - _BrushStart.xy) * scale;
                float position = saturate(dot(offset, segment) / max(dot(segment, segment), 0.000001));
                float distanceToStroke = length(offset - position * segment);
                float mask = 1.0 - smoothstep(0.82 * _BrushSize, _BrushSize, distanceToStroke);
                return lerp(tex2D(_MainTex, input.uv), _BrushColor, mask);
            }
            ENDCG
        }
    }
}
