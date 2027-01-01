// Run from bake.py. Welded positions share a color attribute so UV seams
// don't pin hundreds of edges during simplification.
import {MeshoptSimplifier as mesh} from 'meshoptimizer';
import {readFileSync} from 'node:fs';
await mesh.ready;
const {positions, colors, indices, targets, tank} = JSON.parse(readFileSync(0, 'utf8'));
const p = new Float32Array(positions), c = new Float32Array(colors);
const f = new Uint32Array(indices);
// Hold the bore and the visor at map scale as well as in the portrait.
const locked = new Uint8Array(p.length / 3);
for (let i = 0; i < locked.length; i++) {
    const [r,g,b] = c.subarray(3*i,3*i+3);
    const y = p[i*3+1], z = p[i*3+2];
    if (tank) {
        // Preserve small cyan/amber lenses and gold unit markings.
        if ((g>.36 && b>.42 && r<.28) || (r>.5 && g>.28 && b<.22)) locked[i]=1;
        continue;
    }
    if (z>.396 || (y>.245 && y<.353 && z>-.07 &&
        ((g>.45 && b>.52 && r<.33) || (r>.72 && g>.42 && b<.24)))) locked[i]=1;
}
const lods = targets.map(count => {
    const [faces] = mesh.simplifyWithAttributes(f, p, 3, c, 3,
        [0.069, 0.069, 0.069], locked, count * 3, 1.0);
    return Array.from(faces);
});
process.stdout.write(JSON.stringify(lods));
