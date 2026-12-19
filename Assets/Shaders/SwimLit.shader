// CashWorld: Galaxy Raid - swimming character shader (URP).
// Bends a static Meshy model on the GPU so it swims: tail-driven body waves for fish,
// up-and-down strokes for whales, wing flaps for rays and turtles, bell pulses for jellies,
// an S-shaped serpent wave for dragons, crab legs that step and claws that snap, arms and tails for
// upright figures (Neptune, mermaid, otter), and rippling tentacles for the kraken. Lighting matches URP Lit (PBR, normal map, emission).
Shader "CashWorld/SwimLit"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1,1,1,1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic (R)", 2D) = "black" {}
        _Smoothness ("Smoothness", Range(0,1)) = 0.55
        _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _RimColor ("Rim Glow", Color) = (0.4,0.6,1,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 3

        [Header(Swim)]
        _SwimFwd ("Forward axis (model space)", Vector) = (0,0,1,0)
        _SwimUp ("Up axis (model space)", Vector) = (0,1,0,0)
        _SwimSide ("Side axis (model space)", Vector) = (1,0,0,0)
        _SwimRange ("Fwd min, Fwd max, Up min, Up max", Vector) = (-1,1,-1,1)
        _SwimWidth ("Half width", Float) = 1
        _SwimStyle ("Style 0 Fish 1 Whale 2 Ray 3 Jelly 4 Serpent 5 Rigid 6 Crawl 7 Upright 8 Tentacle", Float) = 0
        _SwimCenter ("Body centre (model space)", Vector) = (0,0,0,0)
        _SwimAmp ("Amplitude (x body length)", Float) = 0.08
        _SwimFreq ("Speed", Float) = 6
        _SwimWaves ("Waves along body", Float) = 0.8
        _SwimPhase ("Phase", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half4 _EmissionColor;
            half4 _RimColor;
            half _RimPower;
            float4 _SwimFwd;
            float4 _SwimUp;
            float4 _SwimSide;
            float4 _SwimRange;
            float _SwimWidth;
            float _SwimStyle;
            float _SwimAmp;
            float _SwimFreq;
            float _SwimWaves;
            float _SwimPhase;
            float4 _SwimCenter;
        CBUFFER_END

        float3 SwimDeform(float3 p)
        {
            float3 f = normalize(_SwimFwd.xyz);
            float3 u = normalize(_SwimUp.xyz);
            float3 s = normalize(_SwimSide.xyz);
            float len = max(1e-6, _SwimRange.y - _SwimRange.x);
            float t = saturate((dot(p, f) - _SwimRange.x) / len);   // 0 = tail, 1 = head
            float tail = 1.0 - t;
            float time = _Time.y * _SwimFreq + _SwimPhase;
            float wave = sin(time - t * 6.2831853 * _SwimWaves);
            float A = _SwimAmp * len;
            int style = (int)round(_SwimStyle);

            if (style == 0)        // fish: side-to-side, tail moves most, head counter-sways a little
            {
                p += s * (A * (tail * tail * 1.1 - 0.12 * t) * wave);
            }
            else if (style == 1)   // whale / orca: slow up-and-down stroke
            {
                p += u * (A * (tail * tail + 0.05) * wave);
            }
            else if (style == 2)   // ray / turtle: wings flap together, tips move most
            {
                float side = dot(p, s) / max(1e-6, _SwimWidth);
                float flap = sin(time - abs(side) * 1.2);
                p += u * (A * 1.3 * side * side * flap);
            }
            else if (style == 3)   // jelly: bell squeezes and opens, tentacles trail
            {
                float hLen = max(1e-6, _SwimRange.w - _SwimRange.z);
                float h = saturate((dot(p, u) - _SwimRange.z) / hLen);   // 0 = bottom, 1 = top
                float pulse = sin(time);
                float3 radial = p - u * dot(p, u);
                p += radial * (_SwimAmp * 1.8 * pulse * h);
                p += u * (A * 0.35 * pulse * h);
                float trail = sin(time * 1.3 - h * 5.0);
                p += s * (A * 0.5 * (1.0 - h) * (1.0 - h) * trail);
            }
            else if (style == 4)   // serpent / dragon: S-shaped wave travelling down the body
            {
                float w2 = sin(time * 0.85 - t * 6.2831853 * _SwimWaves * 1.3 + 1.7);
                p += s * (A * (0.35 + tail) * wave);
                p += u * (A * 0.6 * (0.35 + tail) * w2);
            }
            else if (style == 5)   // rigid walkers and drifters (flamingo, starfish, seahorse, astronaut): fish-like body flow plus a walking bob
            {
                p += s * (A * (tail * tail * 1.0 - 0.1 * t) * wave);
                p += u * (A * 0.3 * tail * max(0.0, sin(time * 2.0 - t * 6.2831853)));
            }
            else if (style >= 6)
            {
                float3 q = p - _SwimCenter.xyz;
                float W = max(1e-6, _SwimWidth);
                float hLen = max(1e-6, _SwimRange.w - _SwimRange.z);
                float h = saturate((dot(p, u) - _SwimRange.z) / hLen);     // 0 = bottom, 1 = top
                float sideN = clamp(dot(q, s) / W, -1.0, 1.0);             // -1 = left edge, 1 = right edge
                float right = sideN > 0.0 ? 1.0 : 0.0;

                if (style == 6)    // crawl (crab): legs lift and step in alternating sets, claws snap, body bobs
                {
                    float legs = smoothstep(0.30, 0.75, abs(sideN));
                    float gait = time + t * 6.2831853 * 1.5 + right * 3.14159265;
                    float lift = max(0.0, sin(gait));
                    p += u * (A * 0.55 * lift * legs * (1.0 - 0.5 * h));
                    p += f * (A * 0.35 * cos(gait) * legs);
                    float claw = smoothstep(0.65, 0.95, t) * smoothstep(0.10, 0.45, abs(sideN));
                    float snap = sin(time * 0.55 + right * 0.8);
                    p += u * (A * 0.45 * claw * snap);
                    p += s * (A * 0.22 * claw * sign(sideN) * snap);
                    p += u * (A * 0.06 * sin(time * 2.0));
                }
                else if (style == 7)   // upright figure (faces the player): arms flap up and down, tail sways side to side, hair sways
                {
                    float reach = max(0.0, abs(sideN) - 0.30);
                    float arms = smoothstep(0.30, 0.80, abs(sideN)) * smoothstep(0.30, 0.60, h);
                    float swing = time + (1.0 - right) * 1.3;
                    p += u * (A * 1.5 * arms * reach * sin(swing));
                    p += s * (A * 0.5 * arms * reach * sign(sideN) * cos(swing));
                    p += f * (A * 0.4 * arms * reach * cos(swing));
                    float low = saturate(1.0 - h / 0.55);
                    p += s * (A * 1.0 * low * low * sin(time * 0.9 - (1.0 - h) * 4.0));
                    p += f * (A * 0.35 * low * sin(time * 0.7 - (1.0 - h) * 3.0));
                    float top = smoothstep(0.78, 1.0, h);
                    p += s * (A * 0.22 * top * sin(time * 0.8 + 1.3));
                    p += u * (A * 0.06 * top * sin(time * 0.6 + 0.4));
                    p += q * (0.015 * sin(time * 0.5));
                }
                else               // tentacle (kraken, faces the player): tentacles curl and swirl, head pulses
                {
                    float3 radial = q - f * dot(q, f);
                    float r = length(radial) / W;
                    float3 rdir = radial / max(1e-5, length(radial));
                    float ang = atan2(dot(q, u), dot(q, s));
                    float arms = smoothstep(0.25, 0.95, r);
                    p += cross(f, rdir) * (A * 0.7 * arms * r * sin(time - r * 5.0 + ang * 2.0));
                    p += rdir * (A * 0.25 * arms * sin(time * 1.2 - r * 3.0 + ang));
                    p += f * (A * 0.3 * arms * r * sin(time * 0.8 - r * 4.0 + ang * 3.0));
                    float head = 1.0 - smoothstep(0.15, 0.45, r);
                    p += radial * (_SwimAmp * 0.9 * head * sin(time));
                }
            }
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 pos = SwimDeform(v.positionOS.xyz);
                VertexPositionInputs p = GetVertexPositionInputs(pos);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 nrm = normalize(i.normalWS);
                float3 tan = normalize(i.tangentWS.xyz);
                float3 bit = i.tangentWS.w * cross(nrm, tan);
                float3 nWS = normalize(TransformTangentToWorld(nTS, half3x3(tan, bit, nrm)));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogFactor;
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo.rgb;
                s.alpha = 1;
                s.metallic = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv).r;
                s.smoothness = _Smoothness;
                s.normalTS = nTS;
                s.occlusion = 1;
                s.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;

                half4 c = UniversalFragmentPBR(inputData, s);

                // Rim glow so characters pop against the dark galaxy
                half rim = pow(1.0 - saturate(dot(nWS, inputData.viewDirectionWS)), _RimPower);
                c.rgb += rim * _RimColor.rgb * _RimColor.a;

                c.rgb = MixFog(c.rgb, i.fogFactor);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };

            V depthVert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(SwimDeform(v.positionOS.xyz));
                return o;
            }

            half depthFrag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex dnVert
            #pragma fragment dnFrag

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            V dnVert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(SwimDeform(v.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 dnFrag(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }

}
