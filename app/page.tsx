import { ClockColorsProvider } from "@/components/ClockColors";
import Details from "@/components/Details";
import Hero from "@/components/Hero";
import OrderReview from "@/components/OrderReview";
import SiteHeader from "@/components/SiteHeader";

// The home page. Next.js turns this file (app/page.tsx) into the "/" route.
// ClockColorsProvider wraps everything so any part of the page can read or change the clock colors.
export default function Home() {
  return (
    <ClockColorsProvider>
      <SiteHeader />
      <main>
        <Hero />
        {/* Buy, right below the clock; it opens "Review your order" before Stripe */}
        <OrderReview />
        {/* "Before you buy": size, setup, shipping (words in data/content.ts) */}
        <Details />
      </main>
    </ClockColorsProvider>
  );
}
