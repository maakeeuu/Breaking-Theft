"""Reception-only surface updates: no exterior or shared-material changes."""
import numpy as np
from pathlib import Path
import MaterialLibrary as ml
def maps(tex):
    # Explicit local seed with a 2m repeat, matching prop UV world metres/2.
    old=ml.rng;ml.rng=np.random.default_rng(424812);ml.set_res(512)
    try:
        # Smooth warm commercial flooring with irregular marble veining and tiny wear, not giant chessboard.
        macro=ml.noise(6)+.45*ml.noise(14);micro=ml.noise(76);fine=ml.rng.normal(0,.27,(ml.N,ml.N))
        veins=np.exp(-np.abs(macro+.26*ml.noise(33))*8.2)
        clouds=ml.noise(4)+.48*ml.noise(12);grain=ml.noise(154)
        a=237+10*clouds-9*veins+2.6*micro+2.1*fine
        h=.17*grain+.15*fine-.22*veins
        smooth=np.clip(.47+.06*clouds-.06*veins,.30,.57)
        ml.export(tex,'LobbyTile',h,a,smooth)
        # Charcoal-brown slate/ceramic wainscot, fine restrained pore texture.
        macro=ml.noise(9)+.37*ml.noise(26);q=ml.noise(133);pits=np.maximum(-q-.4,0)
        h=.26*q+.17*fine-.52*pits;a=240+5.9*macro+2.8*q-7.5*pits+1.5*fine
        ml.export(tex,'LobbySlate',h,a,.37+.04*macro)
        # WetPatch only; WetConcrete's original glossy detail remains unchanged.
        wet=.58+.037*ml.noise(5)+.011*ml.noise(31)
        mask=np.stack((np.zeros_like(wet),np.ones_like(wet),np.ones_like(wet),np.clip(wet,.52,.64)),axis=2)*255
        ml.png(tex/'A1T_PuddleSoft_Mask.png',mask+.5)
    finally:
        ml.rng=old
def records():
    r=ml.rec
    counter=r('A1P_BlueCounter','3856ad',.45,0,'Coat',.27)
    # Moderate laminate highlights; don't force old coated-metal smoothness map onto new counter.
    counter['maskMap']=''
    return[
      r('A1P_LobbyTile','89776b',.53,0,'LobbyTile',.45),
      r('A1P_LobbySlate','494543',.63,0,'LobbySlate',.45),
      counter,
      r('A1P_MerchPrint','ffffff',.54,0,img='A1S_MerchAtlas.png')
    ]
def apply(cat):
    for row in cat:
        if row['name']=='A1P_WetPatch':
            row['baseColor']='#454e50'
            row['smoothness']=.58
            row['maskMap']='Textures/A1T_PuddleSoft_Mask.png'
    for row in records():
        cat[:]=[r for r in cat if r['name']!=row['name']]
        cat.append(row)
