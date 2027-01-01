"""Bake the Meshy Agent exports into the existing rigid infantry skeleton.

Requires Python with numpy and Pillow, and Node with meshoptimizer 1.3.0
installed beside simplify.mjs. Run python Tools/Infantry/bake.py.
"""
import io
import json
import struct
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Program/ModernWarRTS/Assets/Coast/Resources'
SIMPLIFY = Path(__file__).with_name('simplify.mjs')

def read(file):
    data=Path(file).read_bytes()
    length=struct.unpack_from('<I',data,12)[0]
    j=json.loads(data[20:20+length])
    assert len(j['nodes']) == len(j['meshes']) == 1 and j['nodes'][0].get('mesh') == 0
    binary=memoryview(data)[28+length:]
    def view(i):
        v=j['bufferViews'][i]
        a=v.get('byteOffset',0)
        return binary[a:a+v['byteLength']]
    def field(i):
        a=j['accessors'][i]
        return np.frombuffer(view(a['bufferView']),{5126:'<f4',5125:'<u4',5123:'<u2'}[a['componentType']],offset=a.get('byteOffset',0)).reshape(a['count'],-1)
    part=j['meshes'][0]['primitives'][0]
    p=field(part['attributes']['POSITION']).astype(float)
    uv=field(part['attributes']['TEXCOORD_0'])
    f=field(part['indices']).reshape(-1,3)
    im=Image.open(io.BytesIO(view(j['images'][0]['bufferView']))).convert('RGB')
    return p,uv,f,np.asarray(im)
def sample(tex,uv):
    pix=(uv*np.array(tex.shape[1::-1])).astype(int).clip(0,tex.shape[0]-1)
    return tex[pix[...,1],pix[...,0]]

def lods(p, uv, f, tex, targets=(4300,2020,780), tank=False):
    # Sample the inside of each face, respecting UV islands at shared positions.
    tri = uv[f]
    mid = tri.mean(axis=1)
    rgb = sample(tex, .55*mid[:,None,:] + .45*tri).mean(axis=1)
    pos, ids = np.unique(p, axis=0, return_inverse=True)
    faces = ids.ravel()[f]
    attrs = np.zeros_like(pos)
    for i in range(3):
        np.add.at(attrs, faces[:,i], rgb)
    attrs /= np.maximum(1, np.bincount(faces.ravel()))[:,None]
    request = dict(positions=pos.ravel().tolist(), indices=faces.ravel().tolist(),
                   colors=(attrs/255).ravel().tolist(), targets=targets, tank=tank)
    result = subprocess.check_output(['node', str(SIMPLIFY)], input=json.dumps(request).encode())
    by_face = {tuple(sorted(t)):color for t,color in zip(faces, rgb)}
    for indices in json.loads(result):
        triangles = np.asarray(indices).reshape(-1,3)
        colors = np.array([by_face.get(tuple(sorted(t)), attrs[t].mean(axis=0)) for t in triangles])
        # Counter the shading already present in the base colour texture.
        yield pos, triangles, np.clip(colors*1.10+5, 0, 255)


def joints(p, faces, rgb, enemy, far, medic):
    # Neutralize the yaw and staggered feet of the two reference poses.
    # Source +Z is forward. Unity's rifle points along +X.
    x,y,z = p.T
    h = y+.5
    side = np.where(x<0, -1, 1)
    angle = 0 if medic else .435 if enemy else .399
    co, si = np.cos(angle), np.sin(angle)
    depth = z+(.125 if enemy else .132)
    across = x if enemy else x+.012
    if medic:
        depth, across = z-.035, x+.018
    forward = .41*(depth*co+across*si)
    lateral = .41*(across*co-depth*si)
    vertical = np.interp(h, [0,.116,.245,.363,.6,1], [-.173,-.142,-.071,0,.083,.267])
    # Align each shin with the game's IK chain, retaining the toes and knee pads.
    shin = np.clip((.37-h)/.14,0,1)
    offset = np.where(side<0,-.18,-.09) if not enemy else np.where(side<0,-.186,-.076)
    ankle_x = (.133 if enemy else .122)*side
    if medic:
        offset = np.where(side<0,-.012,.076)
        ankle_x = np.where(side<0,-.146,.114)
    forward += shin*(.39*(z-offset)-forward)
    lateral += shin*(side*.046+.39*(x-ankle_x)-lateral)
    vertices = np.stack((forward,vertical,lateral),axis=1)
    # Classify entire triangles. Keep pouches with the belt and the hands
    # with the rifle so barrel elevation and recoil use the existing pivot.
    a,b,d = p[faces].mean(axis=1).T
    arm = (b>-.058)&(b<.235)&((d>.032)|((abs(a)>.127)&(d>-.142)&(b<.125)))
    if medic:
        # Keep the case, handle, gloves and forearms together.
        arm = (b>-.09)&(b<.18)&((d>.193)|((abs(a+.018)>.162)&(d>.06)&(b<.078)))
    leg = b<-.172
    region = np.where(arm,1,0)
    part = 2 + (a>0)*3
    if not far:
        # Each raised knee guard moves as one piece on top of the shin.
        pad = (b<-.191)&(b>-.319)&(rgb[:,0]>132)&(d>np.where(a<0,-.17,-.056))
        if medic:
            pad = (b<-.237)&(b>-.31)&(d>np.where(a<0,.06,.124))
        part += ((b<-.253)|pad).astype(int)+(b<-.385).astype(int)
    region[leg] = part[leg]
    edge = np.stack((faces, np.roll(faces,-1,axis=1)),axis=-1).reshape(-1,2)
    shared, inv = np.unique(np.sort(edge,axis=1), axis=0, return_inverse=True)
    lo,hi = np.full(len(shared),9),np.zeros(len(shared),int)
    np.minimum.at(lo,inv.ravel(),np.repeat(region,3))
    np.maximum.at(hi,inv.ravel(),np.repeat(region,3))
    for joint in (2,3,4,5,6,7):
        cut = shared[(lo!=hi)&(hi==joint)].ravel()
        # Level the seam so the neighbouring pieces overlap through flexion.
        vertices[cut,1] = [-.010,-.071,-.142][(joint-2)%3]
        if medic and joint in (3,6):
            vertices[cut,0] = np.clip(vertices[cut,0],-.027,.027)
    if not far:
        # The original reference stands upright. Compensate the guards for
        # the forward bend of the knee in the game's ready stance.
        guard = np.unique(faces[pad])
        forward = vertices[guard,0]
        weight = np.clip((forward-.013)/.027,0,1)
        vertices[guard,1] += (.003 if medic else .011)*weight
        vertices[guard,0] -= .006*weight
        if medic:
            # Tuck the upper edge of the pad under the thigh when flexed.
            for part in (3,6):
                shin = np.unique(faces[region==part])
                vertices[shin,1] = np.minimum(vertices[shin,1],-.062)
                vertices[shin,0] = np.minimum(vertices[shin,0],.036)
    return vertices, region


def sections(pos, faces, rgb, region):
    # Close exposed seams with an inward fold. Its tip extends across the
    # neighbouring pivot so a bent knee cannot reveal the inside of the leg.
    seams = {}
    chunks = [[] for _ in range(8)]
    for face,color,r in zip(faces,rgb,region):
        chunks[r].append((pos[face],color))
        for i,j in zip(face,np.roll(face,-1)):
            edge = (min(i,j),max(i,j))
            other = seams.pop(edge,None)
            if other is None:
                seams[edge] = (i,j,r,color)
                continue
            u,v,s,tint = other
            if s==r:
                continue
            for first,last,part,adj,c in ((i,j,r,s,color),(u,v,s,r,tint)):
                a,b = pos[first],pos[last]
                tip = (a+b)*.5
                if max(part,adj)>1:
                    joint=max(part,adj)
                    tip[0] = 0
                    tip[2] = -.046 if joint<5 else .046
                    tip[1] = [-.010,-.071,-.142][(joint-2)%3]+(.031 if part>adj else -.031)
                else:
                    tip = np.array([-.008 if part==1 else .045,.064,0])
                chunks[part].append((np.stack((b,a,tip)),c*.78))
    return chunks


def medical_marks(parts):
    # A texture averaged per facet loses small symbols. Clip three strips
    # to the actual helmet and case surfaces, including on the distant LOD.
    green = np.array([0,132,94])
    def cross(part, center, normal, size):
        right = [1,0,0] if normal[2] else [0,0,1]
        up = np.cross(right, normal)
        stamps = []
        for triangle, _ in parts[part]:
            delta = triangle-center
            if (delta@normal).max() < -.014:
                continue
            uv = np.stack((delta@right,delta@up),axis=1)/size
            if (uv.min(axis=0)>1).any() or (uv.max(axis=0)<-1).any():
                continue
            for width,lo,hi in [(1,-.33,.33),(.33,.33,1),(.33,-1,-.33)]:
                poly = list(np.column_stack((triangle,uv)))
                for axis,limit,sign in [(3,width,1),(3,-width,-1),(4,lo,-1),(4,hi,1)]:
                    clipped = []
                    for a,b in zip(poly,poly[1:]+poly[:1]):
                        u,v = (a[axis]-limit)*sign,(b[axis]-limit)*sign
                        if u<=0:
                            clipped.append(a)
                        if u*v<0:
                            clipped.append(a+(b-a)*(u/(u-v)))
                    poly = clipped
                for i in range(2,len(poly)):
                    face = np.array([poly[0],poly[i-1],poly[i]])[:,:3]
                    stamps.append((face+.00065*normal,green))
        assert stamps
        parts[part].extend(stamps)
    cross(0,[.019,.26,0],np.array([.48,.877,0]),.041)
    for side in [-1,1]:
        cross(0,[.006 if side<0 else -.012,.183,.062*side],np.array([0,0,side]),.013)
    cross(1,[.101,.055,-.004],np.array([1,0,0]),.022)


def bake(name, enemy):
    source = read(ROOT/'Art/Models/MeshyAgent'/(name+'.glb'))
    medic = name=='Medic'
    data = io.BytesIO()
    data.write(b'RFL1')
    for tier,(p,f,c) in enumerate(lods(*source)):
        verts,region = joints(p,f,c,enemy,tier==2,medic)
        if medic:
            # Clear the original blurred crown marking beneath the new cross.
            x,y,z = p[f].mean(axis=1).T
            case = (abs(x+.028)<.124)&(z>.255)&(y<.1)&(y>-.06)&(region==1)
            ears = (abs(x+.018)>.115)&(abs(z-.018)<.054)&(abs(y-.325)<.044)
            c[(y>.41)|ears|case] = [255,248,226]
        parts = sections(verts,f,c,region)
        if medic:
            medical_marks(parts)
        # Reversing the winding accounts for the right-to-left handed basis.
        parts_count = sum(map(len,parts))
        print(name, tier, parts_count, [len(part) for part in parts])
        assert parts_count*3<=15000 and all(parts[i] for i in (0,1,2,5))
        for k,part in enumerate(parts):
            pivot = [0,.083,0] if k==1 else [0,0,0]
            if k>=2:
                pivot = [0, -.071*((k-2)%3), -.046 if k<5 else .046]
            data.write(struct.pack('<H',len(part)))
            for triangle,color in part:
                coords = np.rint((triangle[::-1]-pivot)*10000)
                assert abs(coords).max()<32767
                data.write(coords.astype('<i2').tobytes())
                data.write(np.rint(color).clip(0,255).astype('uint8').tobytes())
    (OUT/(name+'Polyart.bytes')).write_bytes(data.getvalue())


if __name__=='__main__':
    bake('Infantry',False)
    bake('RedInfantry',True)
    bake('Medic',False)

