"use client";

// "Your clock": the last stop before paying, right below the configurator.
// A still, straight-on picture of the clock in the chosen colors, every part with its color,
// then Buy and View on your wall. So nobody pays without seeing exactly what they're ordering
// (a friend once bought one in the wrong colors).
//
// The picture is a second small 3D canvas (ClockStill, also used on /success). It's only
// created once this section gets near the screen, so it doesn't slow the page down at the top.

import { useEffect, useRef, useState } from "react";
import BuyButton from "./BuyButton";
import ClockStill from "./ClockStill";
import ViewOnWall from "./ViewOnWall";
import { useClockColors } from "./ClockColors";
import { ZONES } from "@/data/zones";
import { nameFor } from "@/lib/colors";
import sections from "./Sections.module.css";
import styles from "./Review.module.css";

const PARTS = ZONES.filter((z) => z.id !== "fixed");

export default function Review() {
  const { colors } = useClockColors();
  const [near, setNear] = useState(false);
  const ref = useRef<HTMLElement>(null);

  useEffect(() => {
    if (!ref.current) return;
    const watcher = new IntersectionObserver(([e]) => {
      if (e.isIntersecting) {
        setNear(true);
        watcher.disconnect();
      }
    }, { rootMargin: "600px" });
    watcher.observe(ref.current);
    return () => watcher.disconnect();
  }, []);

  return (
    <section id="review" ref={ref} className={sections.section}>
      <div className={sections.heading}>
        <p className="label">Your clock</p>
        <h2 className={sections.title}>Check your colors.</h2>
        <p className={sections.intro}>
          This is the clock we&apos;ll print for you. Make sure every part is the color you want.
        </p>
        <a href="#configure" className={`${sections.more} label`}>
          ↑ Change colors
        </a>
      </div>

      <div className={styles.body}>
        <div className={styles.picture}>{near && <ClockStill colors={colors} />}</div>

        <div className={styles.summary}>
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
            <BuyButton />
            <ViewOnWall />
          </div>
        </div>
      </div>
    </section>
  );
}
