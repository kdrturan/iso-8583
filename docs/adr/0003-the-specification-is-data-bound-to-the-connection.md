# 0003. Keep the specification as data, bound to the connection, never guessed

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

ISO 8583 is a framework, not one format. Which fields exist, their length and content, and how the bitmap is written are agreed between two parties in an interface document, then certified. The message never says which specification it follows.

Bytes cannot tell either: a binary bitmap may happen to be made of valid hex characters, and the same message read under the wrong specification can fail late or not at all.

## Decision

- Field definitions live in a `Specification` (field number to fixed or variable field, content and length), and `Message` knows nothing of any particular field. `Specification.Lab1987` is one instance; another network would be another.
- A server is started with one specification for every connection it accepts. A message is read with the specification of the connection it came on.
- A client sends an `0800` echo test first. If the answer cannot be read, the two sides disagree, and the connection is not used for anything else.

## Alternatives considered

- **Detect the encoding from the bytes:** cannot be done reliably, and a wrong guess reads a valid-looking message with the wrong values.
- **Field definitions in the message class:** simpler for one network, and they would have to be rewritten for the next.

## Consequences

- A disagreement shows at the first message, which carries no money.
- A test shows it: a client with a binary bitmap and a server with an ASCII one fail at the first echo.
