Shader "Lunhui/Watercolor"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0
        _ShadeTint ("Shade Tint", Color) = (0.80, 0.72, 0.78, 1)
        _LightTint ("Light Tint", Color) = (1.03, 1.01, 0.95, 1)
        _Ambient ("Ambient", Range(0,1)) = 0.66
        _Bands ("Tone Bands", Range(2,5)) = 3
        _BandSoft ("Band Softness", Range(0.02,0.5)) = 0.14
        _EdgeDarken ("Edge Darken", Range(0,1)) = 0.30
        _Paper ("Paper Grain", Range(0,0.2)) = 0.05
        _ShadowAmount ("Shadow Amount", Range(0,1)) = 1
        _EmissionColor ("Emission", Color) = (0,0,0,1)
        _CullMode ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        // 手写 ForwardBase：弃用 Surface Shader —— 其自动生成的 v2f_surf.worldNormal
        // 在移动端被强制 mediump，退化三角形产生 NaN 后 GLES/Vulkan 的 clamp(NaN)
        // 输出纯白（D3D11 的 saturate(NaN)=0 吞掉），呈沿三角形边的 1px 白色锯齿线。
        // 本 Pass 全链路 float + centroid 插值 + SafeNormalize + 输出 saturate。
        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            Cull [_CullMode]
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            // 场景开了 Exp2 雾与 Soft 阴影：不吃雾则远景不融进天空，不吃投影则地面
            // 树影/建筑影全消失，画面会更平更糙。fwdbase 负责阴影关键字组合。
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _Cutoff;
            float4 _ShadeTint;
            float4 _LightTint;
            float _Ambient;
            float _Bands;
            float _BandSoft;
            float _EdgeDarken;
            float _Paper;
            float _ShadowAmount;
            float4 _EmissionColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos                  : SV_POSITION;
                centroid float2 uv          : TEXCOORD0;
                centroid float3 worldPos    : TEXCOORD1;
                centroid float3 worldNormal : TEXCOORD2;
                UNITY_FOG_COORDS(3)
                SHADOW_COORDS(4)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            inline float3 SafeNormalize(float3 v, float3 fallback)
            {
                float lenSq = dot(v, v);
                return (lenSq > 1e-8) ? (v * rsqrt(lenSq)) : fallback;
            }

            // 世界空间三角叠加的纸纹：不依赖贴图采样，移动端零额外纹理带宽。
            float PaperGrain(float3 p)
            {
                float n = sin(p.x * 37.1 + p.y * 17.3) * sin(p.y * 29.7 + p.z * 23.9) * sin(p.z * 31.3 + p.x * 19.1);
                return n * 0.5 + 0.5;
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = mul(v.normal, (float3x3)unity_WorldToObject);
                o.worldNormal = SafeNormalize(wn, float3(0, 1, 0));
                TRANSFER_SHADOW(o)
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv) * _Color;
                if (tex.a < _Cutoff) discard;

                float3 n = SafeNormalize(i.worldNormal, float3(0, 1, 0));
                float3 V = SafeNormalize(_WorldSpaceCameraPos.xyz - i.worldPos, float3(0, 0, 1));
                // 代码生成的薄片（树叶/瓦片/布幔）常是单面且法线朝内，统一翻向观察者，
                // 否则整片发黑。
                if (dot(n, V) < 0) n = -n;
                // 与 PrototypeWorld 的太阳一致（Euler 43,-33,0 的反向），否则场景物体明暗
                // 与地面阴影、与主角着色器的固定光向互相打架。
                float3 L = float3(0.398, 0.682, -0.613);

                // 投影并入明暗后再量化：阴影边缘也走色阶边界，得到手绘色块而不是软渐变。
                float atten = saturate(SHADOW_ATTENUATION(i));
                float lit = saturate(dot(n, L) * 0.5 + 0.5) * lerp(1.0, atten, _ShadowAmount);
                float scaled = lit * _Bands;
                float band = floor(scaled);
                float edge = smoothstep(0.5 - _BandSoft, 0.5 + _BandSoft, scaled - band);
                float tone = saturate((band + edge) / _Bands);

                float3 col = tex.rgb * lerp(_ShadeTint.rgb, _LightTint.rgb, tone) * (_Ambient + (1.0 - _Ambient) * tone);

                // 水彩边缘积色：掠射角加深。
                float fres = 1.0 - saturate(dot(n, V));
                col *= 1.0 - _EdgeDarken * fres * fres;

                col *= 1.0 - _Paper + _Paper * 2.0 * PaperGrain(i.worldPos * 9.0);

                // 灯笼/窗纸等自发光在雾前叠加，否则夜间会随雾一起被压掉。
                col += _EmissionColor.rgb;

                UNITY_APPLY_FOG(i.fogCoord, col);
                return float4(saturate(col), 1.0);
            }
            ENDCG
        }

        // 场景的树影/建筑影靠这层投射：没有它植物与房屋脚下就没有投影，
        // 画面会明显发飘。
        Pass
        {
            Name "SHADOWCASTER"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_CullMode]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color;
            float _Cutoff;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv) * _Color;
                if (tex.a < _Cutoff) discard;
                return 0;
            }
            ENDCG
        }
    }

    Fallback Off
}
