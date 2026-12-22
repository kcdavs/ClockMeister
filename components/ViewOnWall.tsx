"use client";

// "View on your wall": augmented reality, like Amazon's "View in your space".
// On a phone, the camera opens and the customer taps a wall to hang a life-size clock there,
// in the colors they picked. iPhone uses Apple's Quick Look, Android uses Chrome's AR or
// Google's Scene Viewer; Google's <model-viewer> handles all of that for us.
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
  }, [phone]);

  // Keep the AR clock painted in the current colors
  useEffect(() => {
    const mats = viewerRef.current?.model?.materials;
    if (!arReady || !mats) return;
    for (const m of mats) {
      const zone = m.name.replace(/^zone_/, "") as ZoneId;
      if (zone !== "fixed" && colors[zone]) m.pbrMetallicRoughness.setBaseColorFactor(colors[zone]);
    }
  }, [arReady, colors]);

  async function onClick() {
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
        disabled={phone && (!arReady || unsupported)}
      >
        {phone && !arReady ? "Loading wall view…" : "View on your wall ↗"}
      </button>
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
