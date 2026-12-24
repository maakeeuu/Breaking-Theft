"""Only two original local A1A checkout print records, no existing material changes."""
from MaterialLibrary import rec
def records():
    return[
      rec('A1P_EnergyDisplayPrint','ffffff',.54,0,img='A1S_EnergyDisplay.png'),
      rec('A1P_GreetingPrint','ffffff',.58,0,img='A1S_GreetingAtlas.png')
    ]
def apply(cat):
    for row in records():
        cat[:]=[r for r in cat if r['name']!=row['name']]
        cat.append(row)
