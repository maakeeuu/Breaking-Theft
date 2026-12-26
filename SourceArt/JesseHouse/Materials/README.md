# Original Jesse House material library

All artwork and PBR texture pixels are generated from authored procedural/vector source; no reference screenshots or downloaded textures are reused. The material catalog is shared by the independent Jesse architecture, interior, and landscape exports.

- `MaterialLibrary.py` generates 20 tileable texture families. `build_maps.py` runs in Blender Python (NumPy). The 512 px swatches represent subtle surface finish; hardwood, bark and lawn maps are 1024 px. Grain, relief and color are authored together. Mesh geometry carries actual roof tiles, radial brick and stone shapes, rather than faking their silhouettes in a map.
- `PrintShop.cs` is a Windows GDI+ vector generator for the original Oriental rug and 2x2 cottonwood foliage-cutout atlas; source includes the complete design. No external fonts/images are bundled.
- `build_catalog.py` writes `Albuquerque/Assets/Art/JesseHouse/JesseMaterialCatalog.json` (71 named records at delivery: 18 JH, 19 JHL, 34 JHP). It reads the literal interior-author palette and validates all mapped filenames/unique slots. Run with Blender background Python. The base map is sRGB, normal is non-color tangent space, and the HDRP Mask Map is linear RGBA: R metallic, G occlusion, B detail mask, A smoothness. UV repeat and material tint are in the catalog; landscape/interior base UVs are 1 repeat/2m, architecture author UVs are 1/m. Catalog tiling accounts for this. `JHL_LeafCluster` is alpha-cutout, not transparent blended.
- Source and generated art are independent of shared/global materials.

For preview, see `../Landscape/preview_landscape.py`, which loads actual architecture/interior meshes into the landscape author scene for local offline visual inspection. It does not write any asset or game state.
