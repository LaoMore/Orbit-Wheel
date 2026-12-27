"""Rebuild icon assets with Pillow and NumPy. Run from the repository root."""
import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
size=2048
Y,X=np.ogrid[-1:1:complex(size),-1:1:complex(size)]
A=np.maximum(0,1-np.hypot((X+0.45)*.75,(Y+.92)*.7))
mask=np.clip((1-(abs(X)**4.8+abs(Y)**4.8)**(1/4.8))*size/2,0,1)
rgb=np.stack([12+A*21,17+A*29,37+A*49,mask*255],axis=2)
im=Image.fromarray(rgb.astype('uint8'))
draw=ImageDraw.Draw(im)
t=Image.new('RGBA',im.size)
dt=ImageDraw.Draw(t)
for i,col in enumerate(['#BBFFEF','#6BFFE0','#3AE7ED','#42C3FC','#599FFF','#827DFE','#A09AFD','#C1C4FF']):
 a=math.pi*i/4
 x,y=1024+643*math.sin(a),1024-643*math.cos(a)
 def circle(d,r,c):d.ellipse((x-r,y-r,x+r,y+r),fill=c)
 circle(draw,201,col)
 circle(draw,113,'#15213B')
 circle(dt,203,'white')
 circle(dt,95,(0,0,0,0))
def shrink(im,n):return im.resize((n,n),Image.Resampling.LANCZOS)
shrink(im,1024).save('assets/OrbitWheel.png')
shrink(t,72).save('macOS/Status.png')
shrink(im,256).save('Windows/OrbitWheel.ico',sizes=[(x,x) for x in [16,20,24,32,40,48,64,128,256]],bitmap_format='bmp')
mac=Image.new('RGBA',(1024,1024))
mac.alpha_composite(shrink(im,840),(92,92))
mac.save('macOS/OrbitWheel.icns')
