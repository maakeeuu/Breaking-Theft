# Saul office | sign shop & surface library

**Units**: metres, Blender +Z up, front faces toward -Y, common origin with Architecture/Environment/Interior. This is the Breaking Bad strip-mall period, not the later Cinnabon scene or the post-series redevelopment. The exterior window sign uses **SAUL GOODMAN / ATTORNEY AT LAW / ¡Se Habla Español!** rather than an invented studio name. Leave practical glass/transparency and trim intact.

## Files
- `SaulBranding.blend` (parent directory): edit-ready front cabinet, metal reveal and supports, reverse-painted window lettering, blue BAIL/BONDS panel and constitutional mural. The second collection is a Blender-only proof rig, excluded from game FBX.
- `Albuquerque/Assets/Art/SaulOffice/SaulBranding.fbx`: same authored meshes, no cameras, lights or collision. Import alongside the three site models at the same origin; do not generate colliders.
- `PrintShop.cs`: original vector print plates drawn offline using Windows GDI+ system fonts (Segoe Script, Georgia, Franklin Gothic Medium, Palatino Linotype). Only rasterized artwork ships; no third-party font files or reference images are distributed.
- `author_materials.py`: Blender 5.3 script generating lossless maps, studio scene, FBX and JSON. Deterministic periodic noise, surface-class-specific porosity, anisotropy, ring structure, weave, grain and gloss. Reference stills were consulted for the palette and composition only, not traced/photo-projected onto geometry.
- `SignageProof.png`: 1100×492 actual Cycles render on owner's PC; shows legibility of cabinet and seven surface swatches.
- `Albuquerque/Assets/Art/SaulOffice/SaulMaterialCatalog.json`: surface assignment contract, generated from fixed architecture swatches and sibling prop artist's palette. Files referenced relative to this JSON.

## Import
Base/albedo sRGB; normals are linear tangent-space. Masks are **R metallic, G occlusion, B detail mask (1), A smoothness**, linear and alpha preserved. Tiling is 1×1 because most mesh UVs already encode real-world density. Print graphics use unique [0,1] UVs. Keep mips on. Window lettering uses alpha-test cutout; empty pixels should disappear, not turn black. Actual storefront glass is transparent. Avoid applying enamel shine globally or tinting the dedicated artwork twice. All textures combined are ~9.3 MB as PNG, with 11 tileable 512px sets and four unique NPOT prints (desktop builds may compress).
  
## Rebuild on the authoring PC
From repository root, render vectors in Windows PowerShell with `Add-Type -Path .\SourceArt\SaulOffice\Branding\PrintShop.cs -ReferencedAssemblies System.Drawing` and `[SaulPrintShop]::Generate((Resolve-Path .\Albuquerque\Assets\Art\SaulOffice\Textures).Path)`, then run Blender with `-b -t 2 -P SourceArt/SaulOffice/Branding/author_materials.py`. Do not replace project-level HDRP/graphics settings. Original Constitution text excerpt is from the public-domain U.S. Constitution, independently typeset. No commercial whole-scene assets or music are included. See ../References.md for period sources.
