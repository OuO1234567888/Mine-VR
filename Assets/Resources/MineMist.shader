Shader "MineVR/GroundMist"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Refuge, _Leaks[3];
            float _Margin, _Clock;

            struct OutData { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; };
            OutData Vert(float3 pos : POSITION)
            {
                OutData o;
                o.world = TransformObjectToWorld(pos);
                o.world.y += .055 * sin(dot(o.world.xz, float2(.76,1.3)) + _Clock * .85);
                o.clipPos = TransformWorldToHClip(o.world);
                return o;
            }

            float Hash(float2 p)
            {
                float3 v = frac(p.xyx * .1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x), f.y);
            }
            half4 Frag(OutData i) : SV_Target
            {
                float2 p = i.world.xz;
                float2 border = abs(p - _Refuge.xy) - _Refuge.zw;
                float edge = max(border.x, border.y);
                float field = edge - _Margin;
                [unroll] for (int n=0; n<3; n++)
                    field = max(field, _Leaks[n].z - distance(p, _Leaks[n].xy));
                field = min(edge, field);
                clip(field);
                float2 uv = GetNormalizedScreenSpaceUV(i.clipPos) - .5;
                float fade = smoothstep(.025,.17,length(uv)) *
                    smoothstep(.65,1.65,distance(i.world,GetCameraPositionWS()));
                float2 flow = float2(.12,-.085)*_Clock;
                float clouds = Noise(p*.64 + flow)*.7 + Noise(p*1.8 - flow)*.3;
                float rim = 1 - smoothstep(.02,.55,field);
                float alpha = (.04 + .19*clouds*clouds + .13*rim) * fade;
                return half4(lerp(half3(.26,.68,.29),half3(.81,1,.32),saturate(clouds*.68+rim)),alpha);
            }
            ENDHLSL
        }
    }
}
