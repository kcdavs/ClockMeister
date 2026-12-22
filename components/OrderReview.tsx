"use client";

// The Buy button, right below the 3D clock (so buyers scroll past their colors first), and the
// "Review your order" window it opens: a still picture of their clock + every part's color,
// then "Looks right: checkout" (BuyButton → Stripe) or "Go back and change".
// Added after a friend bought a clock in colors they didn't mean to pick.
//
// Uses the browser's built-in <dialog> (focus, Escape to close, dims the page behind).

import { useRef, useState } from "react";
import BuyButton from "./BuyButton";
import ClockStill from "./ClockStill";
import { useClockColors } from "./ClockColors";
import { ZONES } from "@/data/zones";
import { nameFor } from "@/lib/colors";
import styles from "./OrderReview.module.css";

const PARTS = ZONES.filter((z) => z.id !== "fixed");

export default function OrderReview() {
  const { colors } = useClockColors();
  const dialog = useRef<HTMLDialogElement>(null);
  const [open, setOpen] = useState(false);

  const show = () => {
    dialog.current?.showModal();
    setOpen(true);
  };
  const close = () => dialog.current?.close();

  return (
    <section className={styles.bar} id="buy">
      <p className={`${styles.price} label`}>Your clock · $350</p>
      <div className={styles.buyCell}>
        <button className={`${styles.buy} label`} onClick={show}>
          Buy this clock · $350 →
        </button>
      </div>

      <dialog
        ref={dialog}
        className={styles.dialog}
        onClose={() => setOpen(false)}
        // a click on the dimmed area outside the window closes it
        onClick={(e) => e.target === dialog.current && close()}
        aria-labelledby="review-title"
      >
        <div className={styles.window}>
          <div className={styles.picture}>{open && <ClockStill colors={colors} />}</div>

          <div className={styles.summary}>
            <div className={styles.head}>
              <p className="label">Review your order</p>
              <h2 id="review-title" className={styles.title}>Is this your clock?</h2>
              <p className={styles.intro}>We print exactly these colors, so check every part.</p>
            </div>

            <ul className={styles.parts}>
              {PARTS.map((z) => (
                <li key={z.id} className={styles.part}>
                  <span className={styles.swatch} style={{ background: colors[z.id] }} />
                  <span className="label">{z.label}</span>
                  <span className={styles.color}>{nameFor(colors[z.id])}</span>
                </li>
              ))}
            </ul>

            <div className={styles.actions}>
              <BuyButton label="Looks right · checkout $350 →" />
              <button className={`${styles.back} label`} onClick={close}>
                ← Go back and change
              </button>
            </div>
          </div>

          <button className={styles.close} onClick={close} aria-label="Close">✕</button>
        </div>
      </dialog>
    </section>
  );
}
