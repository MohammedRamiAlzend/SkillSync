# web

React + TypeScript frontend (Vite). Arabic RTL by default with English toggle, responsive for mobile/tablet/laptop.

## Design system — "workshop ledger"

Identity derived from the subject: people in Syrian cities exchanging crafts
and services, where trust, a face and a city are the currency. Deep pine ink
(`--pine`/`--pine-deep`), brass accent (`--brass`), warm stone paper
(`--paper`), ruled lines and squared tags instead of generic SaaS cards.
Changa for display headings, IBM Plex Sans Arabic for body text. Tokens,
radius scale and the single shadow style live at the top of
`src/index.css`; dials are variance 4, motion 3, density 7. No gradients,
no emoji icons (inline SVG only), loading skeletons and teaching empty
states on every data surface, focus-visible brass outlines, reduced-motion
respected.

Provider profiles are customizable (2026-12-20): section order/show-hide,
platform-palette accent, cover image and professional title, edited beside
a live preview rendered by the same component customers see. Works pin
(top 3), reorder and link to skills; experience entries, ATS CV generation
(PDF/Word), PDF CV upload and the short public link live in the same editor.

## Files

- `index.html`
- `package-lock.json`
- `package.json`
- `tsconfig.json`
- `tsconfig.tsbuildinfo`
- `vite.config.ts`
