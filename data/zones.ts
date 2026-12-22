// Color zones: groups of clock parts that the customer colors together.
// Default colors are real Bambu Lab PLA Basic filaments (see data/filaments.json),
// matched to the colors set in Onshape (2026-11-18 export). Presets: data/presets.ts.
//
// `accent` links a zone to a site color variable: when the customer recolors that zone,
// the matching blocks, buttons and browser toolbar on the site recolor too.

export type ZoneId =
  | "barrel"
  | "numerals"
  | "hands"
  | "driveWheel"
  | "goingTrain"
  | "escWheel"
  | "escPallet"
  | "frontFrame"
  | "rearFrame"
  | "motionWheel"
  | "hourWheel"
  | "minuteArbor"
  | "pendulum"
  | "ratchet"
  | "accents"
  | "fixed";

export type Accent = "--red" | "--blue" | "--yellow";

export const ZONES: {
  id: ZoneId;
  label: string;
  color: string;
  accent?: Accent;
}[] = [
  { id: "barrel", label: "Mainspring barrel", color: "#ffffff" },
  { id: "numerals", label: "Numerals", color: "#000000" },
  { id: "hands", label: "Hands", color: "#000000" },
  { id: "driveWheel", label: "Drive wheel", color: "#c12e1f" },
  { id: "goingTrain", label: "Going train", color: "#c12e1f", accent: "--red" },
  { id: "escWheel", label: "Escape wheel", color: "#fec600", accent: "--yellow" },
  { id: "escPallet", label: "Escape pallet", color: "#fec600" },
  { id: "frontFrame", label: "Front frame", color: "#ffffff" },
  { id: "rearFrame", label: "Rear frame", color: "#ffffff" },
  { id: "motionWheel", label: "Motion works wheel", color: "#0086d6", accent: "--blue" },
  { id: "hourWheel", label: "Hour wheel", color: "#ffffff" },
  { id: "minuteArbor", label: "Minute arbor", color: "#0086d6" },
  { id: "pendulum", label: "Pendulum", color: "#000000" },
  { id: "ratchet", label: "Ratchet", color: "#000000" },
  { id: "accents", label: "Small accent parts", color: "#fec600" },
  { id: "fixed", label: "Stainless hardware (not selectable)", color: "#d4d8dc" },
];

// Decide which zone a part belongs to, from its Onshape name.
// three.js rewrites names slightly ("Part 3" becomes "Part_3"; a repeated name gets "_1" added),
// so we turn underscores back into spaces and match on how the name starts.
// A leading "Mirror " is dropped: it only marks the mirrored copy of a part in Onshape,
// so "Front" and "Front" are the same part.
// isGray tells apart the two parts that are both named "Hour Wheel".
// Onshape names from the 2026-12-21 export ("skeleton frame" branch, Clock Assembly), turned
// into the names the rest of the site uses. Add a line here when a part is renamed in Onshape.
const RENAMED: [RegExp, string][] = [
  [/^$|^mesh\d+( mesh)?$/, "Numeral"], // the 72 dial inlay pieces have no name (three.js calls them "meshN_mesh")
  [/^Part 3$/, "Mainspring Barrel"],
  [/^Part 4$/, "Esc Pallet"], // the anchor
  [/^Wheel 80T/, "Drive Wheel"],
  [/^Arbor W64/, "2nd Wheel"],
  [/^Arbor W60/, "3rd Wheel"],
  [/^Arbor W42/, "4th Wheel"],
  [/^Ratchet click/, "Ratchet"],
  // 2026-12-22 export: parts renamed in Onshape to plain descriptive names
  [/^Mainspring barrel/, "Mainspring Barrel"],
  [/^Drive wheel/, "Drive Wheel"],
  [/^2nd wheel/, "2nd Wheel"],
  [/^3rd wheel/, "3rd Wheel"],
  [/^4th wheel/, "4th Wheel"],
  [/^Escape wheel/, "Esc Wheel"],
  [/^Escape pallet/, "Esc Pallet"],
  [/^Hour hand/, "Hour Hand"],
  [/^Minute hand/, "Minute Hand"],
  [/^Hour wheel/, "Hour Wheel"],
  [/^Hour pinion/, "Hour Pinion"], // the small gray part that used to share the name "Hour Wheel"
  [/^Motion works wheel/, "Motion Works"],
  [/^Minute arbor/, "Minute Arbor"],
  [/^Front frame/, "Front"],
  [/^Back frame/, "Back"],
  [/^Pendulum bob/, "Pendant"],
  [/^Pendulum rod/, "Pendulm Rod"],
  [/^Shoulder bolt/, "Shoulder Bolt"],
];

// A part's name as the site knows it ("Mirror " and three.js's underscores removed, renames applied)
export function partName(rawName: string) {
  const name = rawName.replace(/_/g, " ").replace(/^Mirror /, "").trim();
  const hit = RENAMED.find(([from]) => from.test(name));
  return hit ? hit[1] : name;
}

// isSmall: the part is under 4 cm across. Two parts are both called "Hour Wheel": the big one
// behind the hands (its own zone) and a small one (accents).
export function zoneForPart(rawName: string, isSmall: boolean): ZoneId | null {
  const name = partName(rawName);

  if (name === "Numeral" || /^Part \d+$/.test(name)) return "numerals"; // numeral segments

  if (name.startsWith("Mainspring Barrel")) return "barrel";
  if (name.startsWith("Drive Wheel")) return "driveWheel"; // the large first wheel of the train

  if (/^(2nd|3rd|4th) Wheel/.test(name)) return "goingTrain"; // the going train: 2nd, 3rd and 4th wheels
  if (name.startsWith("Esc Wheel")) return "escWheel";
  if (name.startsWith("Esc Pallet")) return "escPallet";
  if (name.startsWith("Hour Hand") || name.startsWith("Minute Hand")) return "hands";
  if (name.startsWith("Hour Pinion")) return "accents";
  if (name.startsWith("Hour Wheel")) return isSmall ? "accents" : "hourWheel";
  if (name.startsWith("Motion Works")) return "motionWheel";
  if (name.startsWith("Minute Arbor")) return "minuteArbor";
  if (name.startsWith("Front")) return "frontFrame";
  if (name.startsWith("Back")) return "rearFrame";
  if (name.startsWith("Pendant")) return "pendulum";
  if (name.startsWith("Spur gear") || name.startsWith("Ratchet")) return "ratchet";
  // Bought stainless hardware: shown as steel, can't be selected or recolored
  if (name.startsWith("Hex socket") || name.startsWith("Shoulder Bolt")) return "fixed";
  if (name.startsWith("Flat point")) return "fixed"; // M6 grub screws in the pendulum bob
  if (name.startsWith("Heat-set insert")) return "fixed"; // brass/bronze threaded inserts
  if (name === "Mainspring") return "fixed"; // the steel spring inside the barrel
  if (name.startsWith("Pendulm Rod")) return "fixed";
  if (/^\d+mm (Dowel|Tube)/.test(name)) return "fixed"; // dowel pins and tube

  return null; // unknown part: the viewer paints it magenta so it's easy to spot
}

// How each piece of bought hardware looks (it can't be recolored). Steel unless listed here.
export const STEEL = "#b1b6bb";
export function hardwareFinish(rawName: string): { color: string; roughness: number } {
  const name = partName(rawName);
  if (name.startsWith("Heat-set insert")) return { color: "#b08d57", roughness: 0.3 }; // bronze
  if (name === "Mainspring") return { color: "#2a3439", roughness: 0.35 }; // gunmetal grey
  return { color: STEEL, roughness: 0.18 };
}

// The long M4 bolts that hold the two frames together. In the exploded view they're the only
// parts that slide out the back; everything else moves forward.
export const isFrameBolt = (rawName: string) =>
  /^Hex socket.*M4/.test(rawName.replace(/_/g, " "));
