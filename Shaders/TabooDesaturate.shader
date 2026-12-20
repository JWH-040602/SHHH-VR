// 12/08: 지금 씬이 아닌 인물의 텍스처를 회색 쪽으로 구워 내는 블릿 셰이더 (SubwayDesaturate가 Graphics.Blit으로 한 번만 씀)
Shader "TABOO/Desaturate"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Saturation ("Saturation", Range(0, 1)) = 0.25
        _Brightness ("Brightness", Range(0, 2)) = 0.9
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
            sampler2D _MainTex;
            float _Saturation, _Brightness;
            fixed4 frag (v2f_img i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float l = dot(c.rgb, float3(0.299, 0.587, 0.114));
                c.rgb = lerp(l.xxx, c.rgb, _Saturation) * _Brightness;
                return c;
            }
            ENDCG
        }
    }
}
