Shader "Custom/LeafDoubleSided"
{
    Properties
    {
        _Color ("Couleur", Color) = (0.1, 0.4, 0.1, 1)
        _MainTex ("Texture (alpha uniquement)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _Glossiness ("Smoothness", Range(0,1)) = 0.5
        _Metallic ("Metallic", Range(0,1)) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows alphatest:_Cutoff addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;

        struct Input
        {
            float2 uv_MainTex;
            fixed facing : VFACE;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = _Color.rgb;          // couleur unie, comme dans Blender
            o.Alpha = tex.a;                // découpe depuis l'alpha du PNG
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Normal = float3(0, 0, IN.facing > 0 ? 1 : -1); // éclairage correct sur l'envers
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
}