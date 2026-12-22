// Makes the "View on your wall" (AR) copy of the clock model: public/models/clock-ar.glb
// Usage: npm run model:ar      (run after `npm run model`)
//
// Why a second file? Phone AR viewers are pickier than our 3D viewer:
//  - Onshape exports the clock lying down (Z-up). AR needs it standing up (Y-up), face toward +Z,
//    so wall placement puts its back against the wall.
//  - Some AR viewers can't read meshopt compression, so this copy uses Draco, which they all read.
//  - Each color zone gets ONE material named "zone_<id>", so the page can repaint the AR clock
//    in the customer's chosen colors by name (same zone rules as the 3D viewer: data/zones.ts).
import { NodeIO, PropertyType } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { dedup, draco, prune, getBounds } from "@gltf-transform/functions";
import { MeshoptDecoder } from "meshoptimizer";
import draco3d from "draco3dgltf";
import { ZONES, zoneForPart } from "../data/zones.ts";

const IN = "public/models/clock.glb";
const OUT = "public/models/clock-ar.glb";
const STEEL = "#b1b6bb"; // same as ClockViewer

await MeshoptDecoder.ready;
const io = new NodeIO()
  .registerExtensions(ALL_EXTENSIONS)
  .registerDependencies({
    "meshopt.decoder": MeshoptDecoder,
    "draco3d.encoder": await draco3d.createEncoderModule(),
    "draco3d.decoder": await draco3d.createDecoderModule(),
  });

const doc = await io.read(IN);
const root = doc.getRoot();
root.listExtensionsUsed().find((e) => e.extensionName === "EXT_meshopt_compression")?.dispose();

// sRGB hex -> the linear numbers glTF stores
const toLinear = (hex) =>
  [1, 3, 5].map((i) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });

// One material per zone
const materials = {};
for (const z of ZONES) {
  const steel = z.id === "fixed";
  materials[z.id] = doc
    .createMaterial(`zone_${z.id}`)
    .setBaseColorFactor([...toLinear(steel ? STEEL : z.color), 1])
    .setMetallicFactor(steel ? 1 : 0)
    .setRoughnessFactor(steel ? 0.25 : 0.55);
}

const counts = {};
const unmatched = [];
for (const node of root.listNodes()) {
  const mesh = node.getMesh();
  if (!mesh) continue;
  for (const prim of mesh.listPrimitives()) {
    const r = prim.getMaterial()?.getBaseColorFactor()[0] ?? 1;
    const zone = zoneForPart(node.getName(), r > 0.5 && r < 0.8); // same gray test as the viewer
    if (!zone) { unmatched.push(node.getName()); continue; }
    prim.setMaterial(materials[zone]);
    counts[zone] = (counts[zone] ?? 0) + 1;
  }
}

// Stand the clock up: the viewer turns it -90° about X, then 180° about Y. Same here, as one turn.
const scene = root.listScenes()[0];
const upright = doc.createNode("ClockMeister").setRotation([0, Math.SQRT1_2, Math.SQRT1_2, 0]);
for (const child of scene.listChildren()) {
  scene.removeChild(child);
  upright.addChild(child);
}
scene.addChild(upright);

// dedup must NOT merge materials: zones that share a default color still need their own material
await doc.transform(
  dedup({ propertyTypes: [PropertyType.ACCESSOR, PropertyType.MESH, PropertyType.TEXTURE] }),
  prune({ keepAttributes: true }),
  draco(),
);
await io.write(OUT, doc);

const { min, max } = getBounds(scene);
const cm = (i) => ((max[i] - min[i]) * 100).toFixed(1);
console.log(`Wrote ${OUT}`);
console.log(`Size: ${cm(0)} wide × ${cm(1)} tall × ${cm(2)} deep (cm)`);
console.log("Parts per zone:", counts);
if (unmatched.length) console.log("NOT in any zone:", [...new Set(unmatched)]);
