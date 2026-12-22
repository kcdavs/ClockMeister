import Image from "next/image";
import roomPhoto from "@/public/photos/clock-in-room.jpg";
import ClockViewer from "./ClockViewer";
import OrderReview from "./OrderReview";
import Presets from "./Presets";
import styles from "./Hero.module.css";

const SPECS = [
  "$350",
  "Spring driven",
  "Deadbeat escapement",
  "Four-wheel train",
  "3D printed, hand assembled",
];

// The first screen: a narrow column on the left (headline, specs, an empty cell reserved
// for a background illustration, and color blocks), and the live 3D clock on the right,
// taking 75% of the width and running taller than the screen so scrolling reveals the pendulum.
export default function Hero() {
  return (
    <section className={styles.hero}>
      <div className={styles.intro}>
        <p className="label">Mechanical pendulum clock · No. 01</p>
        <h1 className={styles.title}>A clock you can watch.</h1>
        <p className={styles.lede}>
          Every gear on display. 3D printed in the colors you choose, assembled
          by hand, and simple enough to understand at a glance.
        </p>
        <a href="#configure" className={`${styles.button} label`}>
          Configure yours →
        </a>
      </div>

      {/* Buy (opens "Review your order" before Stripe), then the specs, in one cell */}
      <div className={styles.specs}>
        <OrderReview />
        <ul className={`${styles.specList} label`}>
          {SPECS.map((spec) => (
            <li key={spec}>{spec}</li>
          ))}
        </ul>
      </div>

      <div className={styles.presets}>
        <Presets />
      </div>

      {/* A real clock at home, filling this cell (cropped to fit). Location data was stripped.
          sizes: on desktop the cell is tall and narrow, so the photo is drawn wider than the
          cell to fill its height; ask for a big enough copy that it stays sharp. */}
      <div className={styles.window}>
        <Image
          src={roomPhoto}
          alt="A ClockMeister clock hanging on a living room wall beside plants and a big window"
          fill
          sizes="(max-width: 860px) 100vw, 80vw"
          placeholder="blur"
          className={styles.photo}
        />
      </div>

      <div className={styles.block} aria-hidden="true" />
      <div className={styles.blueBlock} aria-hidden="true" />
      <div className={styles.spacer} aria-hidden="true" />

      {/* Click any part of the clock to change its color (see ClockViewer / PartPicker) */}
      <div className={styles.viewer} id="configure">
        <ClockViewer />
      </div>
    </section>
  );
}
