// The crowd's poses from one picture (14 Nov, batching step 4, Yassine: "since they do the same attacks and all, we can bake them").
// Every baked pose of an enemy kind (its 7 states, 8 pictures each) is stored in one texture: one row per pose, one texel per
// corner of the body, its position in RGB. A second texture holds the corner's direction (its normal). Each body drawn picks its
// row through a per instance value, so a whole kind draws in one call whatever its bodies are doing.
// The values come from CrowdRenderer's property block; a material that is not drawn by the crowd leaves _VatOn at 0 and draws its
// own mesh as before.
#ifndef HOLLOWTIDE_CROWD_VAT
#define HOLLOWTIDE_CROWD_VAT

TEXTURE2D(_VatPos);
TEXTURE2D(_VatNrm);
float _VatOn;      // 1 for a crowd draw
float _VatVerts;   // corners in one pose
float _VatW;       // the textures' width in texels

UNITY_INSTANCING_BUFFER_START(CrowdVatProps)
    UNITY_DEFINE_INSTANCED_PROP(float, _VatRow)     // which pose: state * 8 + picture
    UNITY_DEFINE_INSTANCED_PROP(float4, _VatTint)   // the hit flash, burn or frost colour, white when none
UNITY_INSTANCING_BUFFER_END(CrowdVatProps)

// The corner's place and direction in this body's pose. Call after UNITY_SETUP_INSTANCE_ID.
void CrowdVatPose(uint vid, inout float3 positionOS, inout float3 normalOS)
{
    if (_VatOn < 0.5) return;
    uint row = (uint)(fmod(UNITY_ACCESS_INSTANCED_PROP(CrowdVatProps, _VatRow) + 0.5, 1000.0));   // the form rides in the thousands
    uint index = row * (uint)_VatVerts + vid;
    uint width = (uint)_VatW;
    uint2 at = uint2(index % width, index / width);
    positionOS = LOAD_TEXTURE2D_LOD(_VatPos, at, 0).xyz;
    normalOS = LOAD_TEXTURE2D_LOD(_VatNrm, at, 0).xyz * 2.0 - 1.0;
}

// 16 Nov, monster forms: 0 day, 1 night, 2 full moon, 3 blood moon (CrowdRenderer adds form * 1000 to the pose row).
float CrowdVatForm()
{
    if (_VatOn < 0.5) return 0;
    return floor((UNITY_ACCESS_INSTANCED_PROP(CrowdVatProps, _VatRow) + 0.5) / 1000.0);
}

half4 CrowdVatTint()
{
    if (_VatOn < 0.5) return half4(1, 1, 1, 1);
    return (half4)UNITY_ACCESS_INSTANCED_PROP(CrowdVatProps, _VatTint);
}

#endif
