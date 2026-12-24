# ADR-0003: Frontend Stack & Bilingual English/Urdu RTL

- **Status:** Accepted
- **Date:** 2026-12-24

## Context
The initial market is Pakistan, where staff and parents use both English (LTR) and Urdu (RTL) across desktop and low-end mobile phones with intermittent connectivity.

## Decision
- React + TypeScript (strict) + Vite.
- Bilingual i18n (English/Urdu) with automatic `dir="rtl"` / `dir="ltr"` switching, Nastaliq-capable font stack, and logical CSS properties (`margin-inline`, `padding-inline`, `text-align: start`) from day one.
- In-memory access tokens (no JWT stored in `localStorage`) and offline-tolerant attendance queueing via client-generated idempotency keys.
