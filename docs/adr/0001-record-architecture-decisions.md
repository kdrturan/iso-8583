# 0001. Record architecture decisions

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

The lab was built to learn ISO 8583, and most of what was learned is in the choices: what a codec should refuse, where an encoding is decided, what a server does with a message it cannot read. The code shows what was chosen; it does not show what was weighed against it.

## Decision

Each significant decision is recorded as an ADR in `docs/adr/`, using [the template](0000-template.md). A decision is significant when a reasonable engineer could have chosen differently. ADRs are not rewritten; a changed decision gets a new one.

The decisions were taken while the lab was built (18 to 25 December 2026) and are written down together at its end.

## Alternatives considered

- **Comments in the code:** they explain what the code does, rarely why not the alternative.

## Consequences

- The reasoning can be read, and defended, without the code open.
