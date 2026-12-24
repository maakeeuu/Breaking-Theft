from pathlib import Path
import sys
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from MaterialLibrary import build_maps
tex=src.parents[2]/'Albuquerque/Assets/Art/JesseHouse/Textures'
build_maps(tex)
print('JESSE_HOUSE_PBR_READY',len(list(tex.glob('JHT_*.png'))))
