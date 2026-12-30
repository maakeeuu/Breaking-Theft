"""Local 500 m district configuration in UTM 13N. No scene changes on creation."""
import argparse
import datetime
import json
import os
from pathlib import Path
import re

from pyproj import Transformer

ROOT = Path(__file__).resolve().parent
DEFAULT = ROOT/'Piermont.json'
path = Path(os.environ.get('ABQ_DISTRICT', DEFAULT)).resolve()
production = path == DEFAULT
cfg = json.loads(path.read_bytes())
OUTPUT = (ROOT.parent if production else path.parent)/'District'


def validate(value):
    if not re.fullmatch(r'[A-Za-z][A-Za-z0-9_-]{0,62}',value['id']):
        raise ValueError('Unsafe district id')
    a,b,c,d = value['bounds']
    if min(a,b)<-264 or max(c,d)>264 or c-a != 500 or d-b != 500:
        raise ValueError('Expected a local 500 m square with a 36 m apron')
    datetime.date.fromisoformat(value['epoch'])
    if min(value['streetWidth'],value['walkWidth'])<=0:
        raise ValueError('Invalid street section')


def define(folder, name, lon, lat, altitude, epoch, width, sidewalk):
    # New districts are authored in a local frame. Their offset relative to
    # Piermont can be derived directly from the two UTM origins.
    e,n = Transformer.from_crs(4326,32613,always_xy=True).transform(lon,lat)
    unproject = Transformer.from_crs(32613,4326,always_xy=True)
    def envelope(radius):
        return list(unproject.transform_bounds(e-radius,n-radius,e+radius,n+radius))
    data = dict(id=name,epoch=epoch,anchor=[lon,lat],anchorInGame=[0,0],
        bounds=[-250,-250,250,250],altitude=altitude,lidarCentre=[lon,lat],
        lidarEnvelope=envelope(355),osmEnvelope=envelope(390),parcelEnvelope=envelope(340),
        streetWidth=width,walkWidth=sidewalk,adapters=[])
    validate(data)
    if name == 'Piermont':
        raise ValueError('Use a distinct district name')
    folder.mkdir(exist_ok=False,parents=True)
    (folder/'District.json').write_text(json.dumps(data,indent=2)+'\n',encoding='utf8')
    (folder/'ManualOverrides.json').write_text('{}\n',encoding='utf8')


validate(cfg)
if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder',type=Path)
    parser.add_argument('id')
    for key in ('longitude','latitude','altitude'):
        parser.add_argument(key,type=float)
    parser.add_argument('--epoch',default=cfg['epoch'])
    parser.add_argument('--street-width',type=float,required=True)
    parser.add_argument('--sidewalk',type=float,required=True)
    args = parser.parse_args()
    define(args.folder,args.id,args.longitude,args.latitude,args.altitude,args.epoch,args.street_width,args.sidewalk)
