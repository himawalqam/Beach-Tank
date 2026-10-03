BeachRound is a renamed subset of ChillRoundF v3.0 by ChillType.
Source: https://github.com/Warren2060/ChillRound
SIL Open Font License 1.1; full copyright and license included in StreamingAssets/Licenses/ChillRound-OFL.txt.
The derivative family is renamed BeachRound to respect the reserved font names.
BeachRound.ttf and BeachSansSubset.otf are preserved legacy subset sources, no longer used to rebuild UI fonts.

The existing Assets/UI/Beach/BeachSans.asset GUID and rounded material style are retained.
Its complete source is ChillRoundF-v3.ttf (unmodified cached original, 14,260 mapped characters).
It uses Dynamic SDFAA at 40pt / padding 4 / 2048x2048, with multiple atlases as needed.
BeachChineseFallback.asset uses complete NotoSansCJKsc-Regular.otf at the same sampling/padding ratio,
Dynamic 1024x1024, for characters absent from the round face. TMP Settings routes legacy labels through
the same main + fallback chain. Both sources embed font data for Android/WebGL; both dynamic assets
clear editor glyph caches on build. Current text coverage is checked by BeachChineseFontRepair.Validate.
Noto Sans CJK SIL OFL and its original copyright notice are in StreamingAssets/Licenses/NotoSansCJK-OFL.txt.
