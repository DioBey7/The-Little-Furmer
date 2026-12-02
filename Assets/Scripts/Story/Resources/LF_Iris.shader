// Full-screen "iris" wipe for the story cutscenes: everything outside a soft circle is
// covered with _Color. _Center is in 0..1 screen space, _Radius in units of the screen height.
Shader "LittleFurmer/UI Iris"
{
    Properties
    {
        _Color ("Color", Color) = (0.13, 0.08, 0.04, 1)
        _Center ("Center", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius", Float) = 1.2
        _Soft ("Edge softness", Float) = 0.01
        _Aspect ("Aspect (w/h)", Float) = 1.7778
        _RimColor ("Rim color", Color) = (1, 0.79, 0.24, 1)
        _Rim ("Rim width", Float) = 0.012
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; float4 color : COLOR; };

            fixed4 _Color;
            fixed4 _RimColor;
            float4 _Center;
            float _Radius, _Soft, _Aspect, _Rim;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.screen.xy / max(i.screen.w, 1e-5);
                float2 d = uv - _Center.xy;
                d.x *= _Aspect;
                float dist = length(d);
                float outside = smoothstep(_Radius - _Soft, _Radius + _Soft, dist);
                // A thin golden ring just inside the edge, like a storybook frame.
                float ring = smoothstep(_Radius - _Rim - _Soft, _Radius - _Rim, dist) * (1.0 - outside);
                ring *= smoothstep(0.02, 0.06, _Radius) * step(_Radius, 1.5);
                fixed4 col = lerp(_RimColor, _Color, outside);
                col.a = max(outside, ring) * _Color.a * i.color.a;
                return col;
            }
            ENDCG
        }
    }
}
