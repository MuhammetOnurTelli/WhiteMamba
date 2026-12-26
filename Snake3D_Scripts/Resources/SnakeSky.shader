Shader "Snake3D/GradientSky"
{
    Properties
    {
        _Top ("Ust", Color) = (0.08, 0.16, 0.30, 1)
        _Horizon ("Ufuk", Color) = (0.45, 0.56, 0.62, 1)
        _Bottom ("Alt", Color) = (0.08, 0.12, 0.10, 1)
        _SunDir ("Gunes Yonu", Vector) = (0.4, 0.45, 0.75, 0)
        _SunColor ("Gunes Rengi", Color) = (1.0, 0.92, 0.78, 1)
        _NightFactor ("Gece", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Top, _Horizon, _Bottom, _SunColor;
            float4 _SunDir;
            half _NightFactor;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir + float3(0.0, 1e-6, 0.0));
                float y = clamp(d.y, -1.0, 1.0);
                fixed3 sky = y >= 0.0
                    ? lerp(_Horizon.rgb, _Top.rgb, sqrt(max(0.0, y)))
                    : lerp(_Horizon.rgb, _Bottom.rgb, sqrt(max(0.0, -y)));
                float3 sunDir = normalize(_SunDir.xyz + float3(0.0, 1e-5, 0.0));
                float sunDot = saturate(dot(d, sunDir));
                float halo = pow(sunDot, 10.0) * 0.35 * (1.0 - _NightFactor * 0.65);
                float disc = smoothstep(0.9985, 0.9996, sunDot) * (2.5 - _NightFactor * 1.4);
                sky += _SunColor.rgb * (halo + disc);

                // Deterministik gece yıldızları (NaN-güvenli)
                if (y > 0.12 && _NightFactor > 0.05)
                {
                    float3 cell = floor(d * 180.0);
                    float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float starMask = smoothstep(0.9965, 0.9998, h) * smoothstep(0.12, 0.45, y) * _NightFactor;
                    sky += fixed3(0.86, 0.92, 1.0) * starMask * 1.6;
                }
                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
}
