from pathlib import Path
import sys
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from MaterialLibrary import cedar
cedar(src.parents[2]/'Albuquerque/Assets/Art/A1ACarWash/Textures')
print('CEDAR_WEAR_REFINED')
