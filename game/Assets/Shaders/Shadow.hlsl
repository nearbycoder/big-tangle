// The shadow pass most shaders share.
#ifndef BT_SHADOW_INCLUDED
#define BT_SHADOW_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float4 ShadowPos(float3 world, float3 normal) { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, _LightDirection))); }
struct ShIn { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct ShMid { float4 pos : SV_POSITION; };
ShMid ShVert(ShIn v) { ShMid o; UNITY_SETUP_INSTANCE_ID(v); o.pos = ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.n)); return o; }
half4 ShFrag(ShMid i) : SV_Target { return 0; }
#endif
