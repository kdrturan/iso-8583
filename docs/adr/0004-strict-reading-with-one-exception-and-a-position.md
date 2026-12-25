# 0004. Read strictly, with one exception type that carries the byte it broke at

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

The bytes a codec reads come from another system, over a network. They may be cut short, carry a field the specification does not know, or hold a letter where an amount should be. A message read wrongly is worse than one refused: a misread amount or terminal surfaces only at reconciliation.

## Decision

`Message.Read` refuses everything the specification does not allow:

- a field in the bitmap that is not in the specification, a third bitmap (field 65);
- a character that does not belong in a field (a letter in a numeric field, a control byte in text);
- a variable length above the field's maximum, or past the end of the message;
- any byte after the last field.

Every such error is a `MessageFormatException` (a `FormatException`), whose `Position` is the byte it broke at. Writing checks values the same way and throws `ArgumentException`: a value too long for its field is never cut.

## Alternatives considered

- **Read what can be read, ignore the rest:** what NetCore8583 does. Of 890 requests with one byte changed it reads 774; this codec reads 205, each of them a still-valid message.
- **A result type instead of an exception:** a broken message from another system is not an expected business outcome, and the caller decides once, at the edge, what to answer.

## Consequences

- A caller catches one exception type, and the server answers each one with response code 30 ([0007](0007-answer-a-broken-message-and-keep-the-connection.md)).
- An error says where to look: "0x4F does not belong in a field of Numeric. (at byte 54)".
- Each broken input in the tests checks its position, with an ASCII and with a binary bitmap.
