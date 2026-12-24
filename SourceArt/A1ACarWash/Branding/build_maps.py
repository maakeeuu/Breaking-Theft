from pathlib import Path
import sys
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from MaterialLibrary import build_maps
tex=src.parents[2]/'Albuquerque/Assets/Art/A1ACarWash/Textures'
build_maps(tex)
print('A1A_PBR_MAPS_READY',len(list(tex.glob('A1T_*.png'))))
