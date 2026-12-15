// Each extra per-pixel light is drawn again over the first pass and has to land at the same depth. Some GPU drivers
// (the Android emulator's GL translator) round the passes differently and those lights drop out in dark patches,
// so their pass is drawn a hair nearer the camera. The point stays on its view ray: nothing moves on screen.
void passDepth(inout appdata_full v)
{
#ifdef UNITY_PASS_FORWARDADD
    v.vertex.xyz += normalize(ObjSpaceViewDir(v.vertex)) * 0.0002;
#endif
}
