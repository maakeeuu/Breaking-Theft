"""Same-camera G15 classroom lighting regression. Teacher/front wall samples exclude board, clock, furniture, user HUD."""
import argparse,pathlib,json
import numpy as np
from PIL import Image,ImageOps,ImageDraw
WALL_PLAYER=[(.68,.36,.78,.46),(.48,.50,.53,.55),(.8,.52,.85,.58)]
WALL_REFERENCE=[(.06,.14,.12,.19),(.70,.40,.73,.45),(.01,.60,.075,.70)]
def calc(image,boxes):
    im=np.asarray(image.convert('RGB'));h,w,_=im.shape;values=[]
    for a,b,c,d in boxes:values.append(np.median(im[round(h*b):round(h*d),round(w*a):round(w*c)],axis=(0,1)))
    return np.median(values,axis=0).tolist()
def main(args):
    src=Image.open(args.reference);a=Image.open(args.before);b=Image.open(args.after);colors=[calc(src,WALL_REFERENCE),calc(a,WALL_PLAYER),calc(b,WALL_PLAYER)]
    out=dict(referenceSageRGB=colors[0],playerA01SageRGB=colors[1],playerCurrentSageRGB=colors[2],note='Equivalent neutral wall surface selections in source, identical pixel regions in two actual player cameras. Not a global color transform.')
    print(json.dumps(out,indent=2))
    if args.report:args.report.write_text(json.dumps(out,indent=2)+'\n',encoding='utf8')
    if args.sheet:
        result=Image.new('RGB',(1260,270));pen=ImageDraw.Draw(result)
        for i,(label,image) in enumerate([('G15 authoring reference',src),('A01 - previous player camera',a),('Current - actual HDRP player camera',b)]):
            tile=ImageOps.contain(image.convert('RGB'),(420,240));result.paste(tile,(420*i,0));pen.text((4+420*i,243),label+'  wall '+str(colors[i]),fill='white')
        result.save(args.sheet,quality=91)
if __name__=='__main__':
    a=argparse.ArgumentParser();a.add_argument('reference',type=pathlib.Path);a.add_argument('before',type=pathlib.Path);a.add_argument('after',type=pathlib.Path);a.add_argument('--report',type=pathlib.Path);a.add_argument('--sheet',type=pathlib.Path);main(a.parse_args())
