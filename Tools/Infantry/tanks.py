"""Fit the two Meshy Agent tanks to the in-game suspension and cannon.

Run python Tools/Infantry/tanks.py with the dependencies in bake.py and scipy.
Indices below identify connected shells in the original GLBs, not UV islands.
"""
import io
import struct

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

from bake import ROOT, OUT, read, lods


def split(p, f, red):
    pos, ids = np.unique(p, axis=0, return_inverse=True)
    tri = ids.ravel()[f]
    a,b = tri.ravel(),tri[:,[1,2,0]].ravel()
    graph = coo_matrix((np.ones(len(a)),(a,b)),shape=(len(pos),)*2)
    count,labels = connected_components(graph,directed=False)
    assert count == (32 if red else 48), 'Check rig against the new GLB'
    shell = labels[tri[:,0]]
    # Live belts and sprockets are supplied by RunningGear at runtime.
    if red:
        track = [4,5,7,8,9,10,12,22,23,24,25,26,27,28]
        turret = [3,13,14,15,17,20,21]
        barrel = (shell==3)&(p[f,2].mean(axis=1)>.15)
    else:
        track = [1,4,5,6,7,35,36,37,38,39]
        turret = [9,10,11,12,13,14,15,16,18,19,20,22,23,24,26,27,30,31,32,42,43,44,45,46]
        barrel = shell==28
    part = np.where(np.isin(shell,track),-1,np.isin(shell,turret).astype(int))
    part[barrel] = 2
    return part


def fit(p, part, red):
    x,y,z = p.T
    base = .031 if red else .003
    if part==0:
        # Compress the raised glacis just enough to clear a traversing turret.
        forward = (z+.085)*.98 if red else (z+.146)*1.17
        up = np.interp(y,[-.278,-.105,base,.05],[0,.175,.307,.318])
        if not red:
            # Level the two headlight housings on the sloped front plate.
            up += .014*np.clip(x/.12,-1,1)*np.clip((z-.09)/.07,0,1)
        side = x*(1.11 if red else 1.18)
    elif part==1:
        # Local to Traverse. The rotation ring sits at 0.314 above the ground.
        forward = (z+.112)*.90 if red else (z+.212)*.98
        up = np.interp(y,[base,.13,.278],[-.009,.094,.257])
        side = x*(.96 if red else 1.16)
    else:
        # Undo the pitch and slight sideways drift of the source poses.
        # Both bores run from the recoil hinge to the same gameplay muzzle.
        t = (z-.128)/.372 if red else z/.5
        forward = .204+.52*t
        up = .094 + (y-(.132+.033*t if red else .127+.088*t))*1.12
        side = (x if red else x-.005*t)*1.13
    return np.column_stack((forward,up,side))


def palette(rgb, red):
    r,g,b = rgb.T.copy()
    def paint(mask, value):
        rgb[mask] = [(value>>16)&255,(value>>8)&255,value&255]
    if red:
        plate = (r>65)&(r>g*2.1)&(r>b*1.65)
        paint(plate&(r<145),0x8B1F21)
        paint(plate&(r>=145),0xE23828)
        paint((r>145)&(g>85)&(b<g*.5),0xFFAD00)
    else:
        plate = (b>65)&(b>g*1.45)&(b>r*2)
        paint(plate&(b<115),0x10295D)
        paint(plate&(b>=115),0x1748BB)
        paint((g>86)&(b>120)&(r<g*.6)&(b<=g*1.45),0x19EDFF)
        paint((r>120)&(g>75)&(b<g*.42),0xFFB80D)
        paint((r>145)&(g>125)&(b>70)&(g>b*1.13),0xFFF2D4)
    return rgb


def bake_tank(name, red):
    p,uv,f,tex = read(ROOT/'Art/Models/MeshyAgent'/(name+'.glb'))
    region = split(p,f,red)
    data = io.BytesIO()
    data.write(b'TNK1')
    parts = []
    for k in range(3):
        faces = f[region==k]
        used,ix = np.unique(faces,return_inverse=True)
        pos = fit(p[used],k,red)
        # The long sides of each barrel are single strips. Collapsing even
        # a few edges can separate the muzzle from the rest of the gun.
        targets = [len(faces)] if k==2 else [len(faces),int(len(faces)*.55),int(len(faces)*.34)]
        levels = list(lods(pos,uv[used],ix.reshape(-1,3),tex,targets,tank=True))
        parts.append(levels*3 if k==2 else levels)
    for tier in range(3):
        print(name,tier,[len(part[tier][1]) for part in parts])
        for k,part in enumerate(parts):
            points,indices,colors = part[tier]
            colors = palette(colors.copy(),red)
            coords = np.rint(points[indices[:,::-1]]*10000)
            assert abs(coords).max()<32767 and len(coords)>0
            if k==2:
                assert abs(coords[:,:,0].max()-7240)<35
            data.write(struct.pack('<H',len(coords)))
            for face,color in zip(coords,colors):
                data.write(face.astype('<i2').tobytes())
                data.write(np.rint(color).clip(0,255).astype('uint8').tobytes())
    (OUT/(name+'Polyart.bytes')).write_bytes(data.getvalue())


if __name__=='__main__':
    bake_tank('Tank',False)
    bake_tank('RedTank',True)
