// Builds the iPhone AR file (USDZ, Apple's 3D format) for "View on your wall", in the
// customer's colors, told to stick to a WALL (vertical plane) at true size.
// model-viewer's own iPhone file doesn't say "wall" (iOS then treats the clock like a floor
// object), which is why we make our own here with three.js's USDZ exporter.
//
// Orientation: on a wall anchor, Apple's "up" axis (Y) points OUT of the wall, so the clock has
// to be turned to match. Which turn is right is being tested on a real iPhone: VARIANTS below.
// Only loaded on iPhones/iPads, on demand (dynamic import from ViewOnWall).

import * as THREE from "three";
import { GLTFLoader } from "three/examples/jsm/loaders/GLTFLoader.js";
import { MeshoptDecoder } from "three/examples/jsm/libs/meshopt_decoder.module.js";
import { USDZExporter } from "three/examples/jsm/exporters/USDZExporter.js";
import type { Colors } from "@/components/ClockColors";
import { zoneForPart } from "@/data/zones";

const MODEL_URL = "/models/clock.glb"; // the same model as the 3D viewer
const STEEL = "#b1b6bb";

// How to turn the upright clock (face toward +Z, up = +Y) to sit on Apple's wall anchor.
export const VARIANTS = {
  A: new THREE.Euler(-Math.PI / 2, 0, 0, "YXZ"), // face → anchor Y, clock top → anchor -Z
  B: new THREE.Euler(-Math.PI / 2, Math.PI, 0, "YXZ"), // face → anchor Y, clock top → anchor +Z
  C: new THREE.Euler(0, 0, 0), // unchanged: face → anchor Z
} as const;
// "floor" = no wall anchoring: Quick Look sets it on the floor or a table, standing upright.
// The fallback when the phone can't find the wall (plain walls are hard without LiDAR).
export type Variant = keyof typeof VARIANTS | "floor";

let modelPromise: Promise<THREE.Group> | null = null;
export function preloadClock() {
  modelPromise ??= new GLTFLoader()
    .setMeshoptDecoder(MeshoptDecoder)
    .loadAsync(MODEL_URL)
    .then((g) => g.scene);
  return modelPromise;
}

export async function makeWallUsdz(colors: Colors, variant: Variant): Promise<string> {
  const source = await preloadClock();
  const model = source.clone(true);

  // Paint every part its zone color (same rules as the 3D viewer)
  const materials = new Map<string, THREE.MeshStandardMaterial>();
  model.traverse((obj) => {
    if (!(obj instanceof THREE.Mesh)) return;
    const original = obj.material as THREE.MeshStandardMaterial;
    const isGray = original.color.r > 0.5 && original.color.r < 0.8;
    const zone = zoneForPart(obj.name, isGray);
    const key = zone ?? "unknown";
    if (!materials.has(key)) {
      const steel = zone === "fixed";
      materials.set(key, new THREE.MeshStandardMaterial({
        color: steel ? STEEL : zone ? colors[zone] : "#ff00ff",
        metalness: steel ? 1 : 0,
        roughness: steel ? 0.25 : 0.55,
      }));
    }
    obj.material = materials.get(key)!;
  });

  // Stand it up like the 3D viewer does (Onshape exports Z-up): -90° about X, then 180° about Y
  const tilted = new THREE.Group();
  tilted.rotation.x = -Math.PI / 2;
  tilted.add(model);
  const upright = new THREE.Group();
  upright.rotation.y = Math.PI;
  upright.add(tilted);

  // Center it left-right and top-bottom, with its BACK at 0, so it sits flush on the wall
  upright.updateMatrixWorld(true);
  const box = new THREE.Box3().setFromObject(upright);
  const centered = new THREE.Group();
  centered.add(upright);
  const floor = variant === "floor";
  upright.position.set(
    -(box.min.x + box.max.x) / 2,
    floor ? -box.min.y : -(box.min.y + box.max.y) / 2, // on the floor: bottom at 0
    floor ? -(box.min.z + box.max.z) / 2 : -box.min.z, // on the wall: back at 0
  );

  // Turn it to match Apple's wall anchor
  const scene = new THREE.Scene();
  const turned = new THREE.Group();
  if (!floor) turned.rotation.copy(VARIANTS[variant]);
  turned.add(centered);
  scene.add(turned);
  scene.updateMatrixWorld(true);

  const data = await new USDZExporter().parseAsync(scene, {
    ar: { anchoring: { type: "plane" }, planeAnchoring: { alignment: floor ? "horizontal" : "vertical" } },
    includeAnchoringProperties: !floor,
    quickLookCompatible: true,
  });
  return URL.createObjectURL(new Blob([data], { type: "model/vnd.usdz+zip" }));
}

// Open a USDZ file in Apple's AR Quick Look. #allowsContentScaling=0 = no pinch-to-resize.
export function openQuickLook(url: string) {
  const a = document.createElement("a");
  a.rel = "ar";
  a.href = `${url}#allowsContentScaling=0`;
  a.appendChild(document.createElement("img")); // Safari only treats it as AR with an <img> inside
  document.body.appendChild(a);
  a.click();
  a.remove();
}

// Does this browser open AR Quick Look? (iPhone/iPad Safari and other iOS browsers)
export const supportsQuickLook = () =>
  typeof document !== "undefined" && document.createElement("a").relList.supports("ar");
