"use client";

// "View on your wall": augmented reality, like Amazon's "View in your space".
// On a phone, the camera opens and the customer taps a wall to hang a life-size clock there,
// in the colors they picked.
//  - iPhone/iPad: Apple's AR Quick Look, with a file we build ourselves (lib/wallUsdz.ts) so it
//    sticks to the WALL and can't be resized. Add ?artest=1 to the page link to get test buttons
//    for the three possible orientations (A/B/C) while we find the right one on a real iPhone.
//  - Android: Chrome's AR or Google's Scene Viewer, through Google's <model-viewer>.
// On a computer, the button shows a QR code: scanning it opens this page on the phone with the
// same colors (they ride along in the link as ?clock=...).
//
// model-viewer is a self-contained file in public/vendor (it carries its own copy of three.js,
// so it can't clash with ours). It's only downloaded once this button scrolls into view on a phone.
// The AR model is public/models/clock-ar.glb (npm run model:ar): one material per color zone,
// named zone_<id>, which is how we repaint it.

import { useEffect, useRef, useState, useSyncExternalStore } from "react";
import QRCode from "qrcode";
import { useClockColors, Colors } from "./ClockColors";
import { ZONES, ZoneId } from "@/data/zones";
import { filaments } from "@/lib/colors";
import styles from "./ViewOnWall.module.css";

const MODEL_VIEWER_JS = "/vendor/model-viewer-4.4.0.min.js";
const AR_MODEL = "/models/clock-ar.glb";

// Colors <-> a short link code: one filament id per zone, in ZONES order.
const PICKABLE = ZONES.filter((z) => z.id !== "fixed");
const byHex = new Map(filaments.map((f) => [f.hex.toLowerCase(), f.id]));
const byId = new Map(filaments.map((f) => [f.id, f.hex]));

function encodeColors(colors: Colors) {
  return PICKABLE.map((z) => byHex.get(colors[z.id].toLowerCase()) ?? "").join(".");
}
function decodeColors(code: string): Partial<Colors> | null {
  const ids = code.split(".");
  if (ids.length !== PICKABLE.length) return null;
  const out: Partial<Colors> = {};
  for (const [i, z] of PICKABLE.entries()) {
    const hex = byId.get(ids[i]);
    if (!hex) return null; // anything unknown: ignore the whole link
    out[z.id as ZoneId] = hex;
  }
  return out;
}

// The bits of model-viewer's API we use
type ModelViewer = HTMLElement & {
  canActivateAR: boolean;
  activateAR: () => Promise<void>;
  model?: {
    materials: {
      name: string;
      pbrMetallicRoughness: { setBaseColorFactor: (c: string) => void };
    }[];
  };
};

// Phone or computer? (a touch screen as the main pointer = phone or tablet)
const COARSE = "(pointer: coarse)";
function watchPointer(onChange: () => void) {
  const query = window.matchMedia(COARSE);
  query.addEventListener("change", onChange);
  return () => query.removeEventListener("change", onChange);
}
const isPhone = () => window.matchMedia(COARSE).matches;
const never = () => () => {};
const isIos = () => document.createElement("a").relList.supports("ar"); // AR Quick Look
// Wall orientation for the main button. "A" = the usual turn for Apple's wall anchors
// (its Y axis points out of the wall). The ?artest=1 buttons can confirm B/C if needed.
const IOS_DEFAULT: "A" | "B" | "C" = "A";
const notKnownOnServer = () => null;

let scriptLoading: Promise<void> | null = null;
function loadModelViewer() {
  scriptLoading ??= new Promise((resolve, reject) => {
    const s = document.createElement("script");
    s.type = "module";
    s.src = MODEL_VIEWER_JS;
    s.onload = () => resolve();
    s.onerror = reject;
    document.head.appendChild(s);
  });
  return scriptLoading;
}

export default function ViewOnWall() {
  const { colors, setColors } = useClockColors();
  const phone = useSyncExternalStore<boolean | null>(watchPointer, isPhone, notKnownOnServer);
  const [arReady, setArReady] = useState(false);
  const [unsupported, setUnsupported] = useState(false);
  const [qr, setQr] = useState<string | null>(null);
  const ios = useSyncExternalStore(never, isIos, () => false);
  const [preparing, setPreparing] = useState(false);
  const [testMode] = useState(() => typeof window !== "undefined" && new URLSearchParams(window.location.search).has("artest"));
  const buttonRef = useRef<HTMLButtonElement>(null);
  const viewerRef = useRef<ModelViewer | null>(null);
  const holderRef = useRef<HTMLDivElement>(null);

  // Arrived from a QR code? Use the colors in the link once.
  useEffect(() => {
    const code = new URLSearchParams(window.location.search).get("clock");
    const fromLink = code && decodeColors(code);
    if (fromLink) setColors(fromLink);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // On phones: when the button comes into view, load model-viewer and the AR model,
  // so it's ready by the time they tap (AR has to start right on the tap).
  useEffect(() => {
    if (!phone || !buttonRef.current) return;
    const watcher = new IntersectionObserver(async ([entry]) => {
      if (!entry.isIntersecting || viewerRef.current) return;
      watcher.disconnect();
      if (ios) {
        // iPhone: no model-viewer needed, just get the clock model ready
        const { preloadClock } = await import("@/lib/wallUsdz");
        await preloadClock();
        setArReady(true);
        return;
      }
      await loadModelViewer();
      const mv = document.createElement("model-viewer") as ModelViewer;
      mv.setAttribute("src", AR_MODEL);
      mv.setAttribute("ar", "");
      mv.setAttribute("ar-modes", "webxr scene-viewer quick-look");
      mv.setAttribute("ar-placement", "wall");
      mv.setAttribute("ar-scale", "fixed"); // true size: no pinching it bigger or smaller
      mv.setAttribute("alt", "A ClockMeister clock in your room");
      mv.className = styles.viewer;
      mv.addEventListener("load", () => {
        viewerRef.current = mv;
        setUnsupported(!mv.canActivateAR);
        setArReady(true);
      });
      holderRef.current?.appendChild(mv);
    }, { rootMargin: "200px" });
    watcher.observe(buttonRef.current);
    return () => watcher.disconnect();
  }, [phone, ios]);

  // Keep the AR clock painted in the current colors
  useEffect(() => {
    const mats = viewerRef.current?.model?.materials;
    if (!arReady || !mats) return;
    for (const m of mats) {
      const zone = m.name.replace(/^zone_/, "") as ZoneId;
      if (zone !== "fixed" && colors[zone]) m.pbrMetallicRoughness.setBaseColorFactor(colors[zone]);
    }
  }, [arReady, colors]);

  // iPhone: build the wall-anchored AR file in the current colors, then open Quick Look
  async function openOnIphone(variant: "A" | "B" | "C" | "floor") {
    setPreparing(true);
    try {
      const { makeWallUsdz, openQuickLook } = await import("@/lib/wallUsdz");
      openQuickLook(await makeWallUsdz(colors, variant));
    } finally {
      setPreparing(false);
    }
  }

  async function onClick() {
    if (phone && ios) return openOnIphone(IOS_DEFAULT);
    if (phone) {
      if (arReady && !unsupported) await viewerRef.current?.activateAR();
      return;
    }
    // Computer: show (or hide) a QR code for this page with the current colors
    if (qr) return setQr(null);
    const url = new URL(window.location.href);
    url.search = "";
    url.hash = "configure";
    url.searchParams.set("clock", encodeColors(colors));
    setQr(await QRCode.toDataURL(url.toString(), { margin: 1, width: 360, color: { dark: "#141414", light: "#f2ede3" } }));
  }

  if (phone === null) return null;

  return (
    <div className={styles.wall}>
      <button
        ref={buttonRef}
        className={`${styles.button} label`}
        onClick={onClick}
        disabled={phone && (!arReady || unsupported || preparing)}
      >
        {phone && !arReady ? "Loading wall view…" : preparing ? "Preparing your clock…" : "View on your wall ↗"}
      </button>
      {phone && ios && arReady && (
        <details className={styles.tips}>
          <summary className={styles.note}>Tips for placing it</summary>
          <ol className={styles.note}>
            <li>Stand about 3 feet from the wall, in good light.</li>
            <li>Aim at a spot with some detail: a light switch, outlet or picture frame. Plain walls are hard for the phone to see.</li>
            <li>Move the phone slowly side to side until the clock appears.</li>
            <li>Drag it with one finger to slide it along the wall. It&apos;s always true size.</li>
            <li>Something off? Tap <b>Object</b> at the top, then <b>AR</b>, to start over.</li>
          </ol>
          <button className={styles.textButton} disabled={preparing} onClick={() => openOnIphone("floor")}>
            Can&apos;t find your wall? Stand it on the floor instead
          </button>
        </details>
      )}
      {phone && ios && testMode && arReady && (
        <div className={styles.tests}>
          <p className={styles.note}>Test: which one hangs right on the wall?</p>
          {(["A", "B", "C"] as const).map((v) => (
            <button key={v} className={`${styles.button} label`} disabled={preparing} onClick={() => openOnIphone(v)}>
              Wall test {v}
            </button>
          ))}
        </div>
      )}
      {phone && unsupported && (
        <p className={styles.note}>This phone doesn&apos;t support AR, sorry.</p>
      )}
      {qr && (
        <div className={styles.qr}>
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src={qr} alt="QR code: opens this clock on your phone" width={180} height={180} />
          <p className={styles.note}>
            Scan with your phone&apos;s camera to see this clock, in these colors, life-size on your wall.
          </p>
        </div>
      )}
      <div ref={holderRef} />
    </div>
  );
}
