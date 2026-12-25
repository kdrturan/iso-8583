# Lab report

What was built, how it was checked, and what was found. The decisions themselves are in [the ADRs](adr).

## Steps

| Step | What | Tests after it |
|---|---|---|
| L.1 | Solution, build rules, the message type indicator | 30 |
| L.2 | Primary bitmap, fixed-length fields, the first message decoded by hand | 74 |
| L.3 | LLVAR and LLLVAR fields, the secondary bitmap, the specification | 122 |
| L.4 | The message: read, write, round trip, PAN masking, broken input | 151 |
| L.5 | A binary bitmap, chosen in the specification | 183 |
| L.6 | TCP: length-prefixed frames, the echo server and client | 219 |
| L.7 | Comparison with NetCore8583 | 255 |
| L.8 | This report, the README and the ADRs | 255 |

L.1 is two commits, every other step one, and each commit builds and passes its tests on its own.

## How it was checked

- **Messages decoded by hand.** An authorization request and its approval, and an echo test and its answer, are written out byte by byte in the tests, each field commented. The codec must read them to those values and write them back to those bytes.
- **Broken input, with the byte it breaks at.** Each case asserts the position in the error, once with an ASCII and once with a binary bitmap: a test that only expects "some exception" passes for the wrong reason.
- **Mutation testing, by hand.** In L.4 to L.6 the code was changed on purpose, one change at a time (such as a boundary moved by one or a check removed), and the tests run against each change. All 42 changes were caught. One was caught only after a test was fixed: its message lacked field 39 in the bitmap, so it passed through a format error instead of the path it meant to test.
- **Real sockets.** The TCP tests use the loopback address and a free port, a stream that returns one byte a read, messages split with delays, two messages in one write, a server that never answers and a peer that leaves inside a frame.
- **A second implementation.** NetCore8583 writes the same bytes as the codec for every message decoded by hand, with both bitmap encodings.

## Findings

**A hex character is a byte.** In an ASCII bitmap each character carries four bits of the bitmap and takes eight bits of the message: `'7'` is `0x37`, and its low half is the digit. A binary bitmap is half as long and cannot be read with the eye.

**Bytes mean nothing without the agreement.** `0x41` is `'A'`, the number 65, or fields 2 and 8 of a binary bitmap, depending on what the reader expects. A client with a binary bitmap talking to a server with an ASCII one fails at the first echo. The server cannot read the request and answers 30; the client cannot read the answer either: in its ASCII bitmap, read as binary, it finds field 19, which is not in the specification (at byte 6).

**One read is not one message.** `ReadAsync` returns at most what was asked for. Without the length prefix and `ReadExactlyAsync`, the test stream that returns one byte a read breaks every message.

**Strict and loose readers differ a lot.** Of 890 authorization requests with one byte changed after the MTI, NetCore8583 reads 774 and the codec 205. Every one of the 205 is a still-valid message, and NetCore8583 reads it too. Both refuse all 108 requests cut short.

| Case | NetCore8583 | This codec |
|---|---|---|
| A letter in the amount | Read | Refused at byte 54 |
| 11 characters written into a field of 8 | Cut to 8, no error | `ArgumentException` |
| A message type with no parse map | `KeyNotFoundException` | One specification reads every type |
| A bitmap character that is not hex | "cannot parse fields" | Refused at byte 12 |
| Debug text | PAN in the clear | PAN masked |

**What a library offers is real.** With numbers in BCD and a binary bitmap, NetCore8583 writes the echo test in 28 bytes; the codec, in ASCII, in 55.

## Next

A cards module in the banking project will use NetCore8583 with validation of its own ([ADR 0008](adr/0008-netcore8583-with-our-own-validation-for-cards.md)). It also needs a way to hold an amount in the ledger (available balance is not balance), reversals for answers that never came, and a PAN that is never stored in the clear.
