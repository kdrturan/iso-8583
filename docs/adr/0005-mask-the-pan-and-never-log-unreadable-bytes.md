# 0005. Mask the PAN, and never log the bytes of a message that cannot be read

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

The PAN (field 2) is the card number. PCI DSS allows at most its first six and last four digits to be shown; logs are read by many people and kept for a long time.

## Decision

- `Message.ToString()` masks the PAN: `411111******1111`. Logs print messages only through it.
- When bytes cannot be read as a message, the server logs their count and the error, never the bytes, in text or in hex: a broken message may still hold a PAN in the clear.

## Alternatives considered

- **Mask in the logging layer:** every logger would have to know where a PAN is, and one that does not leaks it.
- **Log broken bytes for debugging:** the error already carries the position it broke at ([0004](0004-strict-reading-with-one-exception-and-a-position.md)).

## Consequences

- A message can be logged safely without thinking about it.
- Tests check that neither the PAN nor its hex appears in the log.
- Debugging a broken message needs a capture taken on purpose, not the log.
