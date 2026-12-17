// Scam Sense surface shader: the Standard (PBR) look plus a tiling surface texture (wood grain, brushed metal, fabric,
// paint, tiles ...), so flat-colour materials read as real materials while keeping their colour.
//   - The texture is a grey detail map (0.5 = no change) and a normal map, projected from three sides in the object's
//     own space and scaled by the object's size, so it needs no UVs, never stretches on scaled cubes, and does not
//     swim when doors or drawers move. Statically batched objects project in world space, which looks the same.
//   - Property names match the Standard shader (_Color, _Glossiness, _Metallic, _EmissionColor, _MainTex), so the
//     room builders and scripts that set those keep working.
// Materials are converted by Tools > Scam Sense > Visual Style > Apply Surface Textures (Assets/Editor/SurfaceTextures.cs).
Shader "ScamSense/Surface"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo (optional, uses UVs)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.5
        _Metallic ("Metallic", Range(0,1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)

        [Header(Surface texture)]
        [NoScaleOffset] _SurfaceTex ("Detail (grey, 0.5 = no change)", 2D) = "grey" {}
        [NoScaleOffset][Normal] _SurfaceNormal ("Normal map", 2D) = "bump" {}
        _SurfaceScale ("Tiles per metre", Float) = 1
        _SurfaceAlbedo ("Colour variation", Range(0,1)) = 0.5
        _SurfaceBump ("Bump strength", Range(0,2)) = 1
        _SurfaceGloss ("Smoothness variation", Range(0,1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        sampler2D _MainTex, _SurfaceTex, _SurfaceNormal;
        half4 _Color, _EmissionColor;
        half _Glossiness, _Metallic, _SurfaceAlbedo, _SurfaceBump, _SurfaceGloss;
        float _SurfaceScale;

        struct Input
        {
            float2 uv_MainTex;
            float3 objPos;
            float3 objNormal;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 scale = float3(length(unity_ObjectToWorld._m00_m10_m20),
                                  length(unity_ObjectToWorld._m01_m11_m21),
                                  length(unity_ObjectToWorld._m02_m12_m22));
            o.objPos = v.vertex.xyz * scale;
            o.objNormal = v.normal;
        }

        // World-space normal -> the tangent space Standard lighting expects.
        float3 WorldToTangentNormal(Input IN, float3 n)
        {
            float3 t2w0 = WorldNormalVector(IN, float3(1, 0, 0));
            float3 t2w1 = WorldNormalVector(IN, float3(0, 1, 0));
            float3 t2w2 = WorldNormalVector(IN, float3(0, 0, 1));
            return normalize(mul(float3x3(t2w0, t2w1, t2w2), n));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = normalize(IN.objNormal);
            half3 w = pow(abs(n), 4);
            w /= (w.x + w.y + w.z);

            float3 p = IN.objPos * _SurfaceScale;
            half3 axisSign = n < 0 ? -1 : 1;
            float2 uvX = p.zy, uvY = p.xz, uvZ = p.xy;
            uvX.x *= axisSign.x; uvY.x *= axisSign.y; uvZ.x *= -axisSign.z;

            half d = tex2D(_SurfaceTex, uvX).r * w.x + tex2D(_SurfaceTex, uvY).r * w.y + tex2D(_SurfaceTex, uvZ).r * w.z;
            half k = lerp(1, d * 2, _SurfaceAlbedo);

            // Triplanar normal, whiteout blend (Ben Golus), in object space.
            half3 tX = UnpackScaleNormal(tex2D(_SurfaceNormal, uvX), _SurfaceBump);
            half3 tY = UnpackScaleNormal(tex2D(_SurfaceNormal, uvY), _SurfaceBump);
            half3 tZ = UnpackScaleNormal(tex2D(_SurfaceNormal, uvZ), _SurfaceBump);
            tX.x *= axisSign.x; tY.x *= axisSign.y; tZ.x *= -axisSign.z;
            tX = half3(tX.xy + n.zy, abs(tX.z) * n.x);
            tY = half3(tY.xy + n.xz, abs(tY.z) * n.y);
            tZ = half3(tZ.xy + n.xy, abs(tZ.z) * n.z);
            float3 objN = normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z);

            half4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb * k;
            o.Normal = WorldToTangentNormal(IN, UnityObjectToWorldNormal(objN));
            o.Metallic = _Metallic;
            o.Smoothness = saturate(_Glossiness * lerp(1, d * 2, _SurfaceGloss));
            o.Emission = _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
