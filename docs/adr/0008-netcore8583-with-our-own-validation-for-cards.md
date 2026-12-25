# 0008. For a cards module, use NetCore8583 with validation of our own

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

The lab's codec was compared with NetCore8583 2.5.1 (MIT), the best known ISO 8583 library for .NET, set up with the same specification:

- For every message taken apart by hand, both write the same bytes, with an ASCII and with a binary bitmap, and each reads what the other writes.
- NetCore8583 reads bytes after the last field, letters in the amount and a PAN of 25 digits. It cuts a value too long for its field without an error, and writes letters into a numeric field. A message type with no parse map throws `KeyNotFoundException`, not its `ParseException`. Its debug text shows the PAN.
- It has what this codec has not: BCD and binary fields, EMV TLV (field 55), ISO headers, templates, trace numbers, XML configuration.

A cards module in a banking project (an issuer that answers `0100` and holds the amount) needs both: the encodings of a real network and strict validation.

## Decision

A cards module reads and writes messages with NetCore8583, and validates them with code of its own:

- before writing, each value is checked against the field's length and content, so nothing is cut;
- after reading, the same checks, plus no bytes after the last field;
- `KeyNotFoundException` from reading is treated as a format error;
- messages are logged with the PAN masked, never with `DebugString()`.

## Alternatives considered

- **This lab's codec, extended with BCD:** strict and fully understood, and every encoding and EMV would have to be written and maintained.
- **NetCore8583 alone:** everything is ready, and the differences above go unnoticed until reconciliation.

## Consequences

- Field definitions exist twice, in NetCore8583's parse maps and in the validation. Tests that compare bytes, like the lab's, must keep them in step.
- The comparison tests show what the validation has to catch; they move with the library to the cards module.
- Upgrading NetCore8583 means running them again.
