// The look panel's "this pass alone" views (15 Nov, Yassine: "I want to see each level alone and combinations"). One global number,
// set by LookPanel.cs, read by every shader of the world; 0 is the game as it is and costs one compare per pixel.
//   1 how far things are (near white, far black)     2 which way surfaces face (as colours)
//   3 where shadows fall (white lit, black shaded)   4 colour only (no outline, no light, no shadow)
//   5 outlines only (everything else plain grey)     6 the soft corner shading picture alone
//   7 what the sun sees (distance from the sun camera, near white)
// This file: the number and the outline test, included anywhere. The colour views: LookViewColour.hlsl, after Lighting.hlsl
// (two files, because Unity includes a file only once per shader, whatever its guards say: 15 Nov, the first build drew black).
#ifndef HOLLOWTIDE_LOOKVIEW_BASE
#define HOLLOWTIDE_LOOKVIEW_BASE
float _HollowtideView;
float _HollowtideOutlineOff;   // 1: the panel's outline switch is off
int LookViewNow() { return (int)round(_HollowtideView); }
// The outline is drawn in the game and in the outlines-only view; every other view hides it, and so does the switch.
bool LookOutlineHidden() { int v = LookViewNow(); return (v != 0 && v != 5) || (_HollowtideOutlineOff > 0.5 && v != 5); }
// Shaders that are neither body nor ground (fog, glows, marks): hidden in every view.
bool LookOtherHidden() { return LookViewNow() != 0; }
#endif
