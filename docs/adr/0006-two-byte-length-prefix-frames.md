# 0006. Frame each message with a two-byte big-endian length prefix

- **Status:** Accepted
- **Date:** 2026-12-25

## Context

TCP carries a stream of bytes, not messages. Two messages written one after the other may arrive stuck together, and one message may arrive in pieces; one read may return a single byte.

## Decision

Each message is preceded by its length, two bytes, big-endian, not counting the prefix itself. A message is at most 65,535 bytes. The prefix and the message are written with one write. Reading takes the two bytes, then exactly that many more, however many reads it takes (`ReadExactlyAsync`).

A connection closed between frames ends cleanly; one closed inside a frame is an error.

## Alternatives considered

- **A delimiter, such as ETX:** a binary field may contain the delimiter byte.
- **Four bytes, or the length in ASCII digits:** both are used by some networks; two binary bytes are the most common, and the choice belongs in the agreement with the other side.

## Consequences

- A test stream that returns one byte a read shows that messages still arrive whole.
- A frame also tells where a broken message ends, so the next one can still be read ([0007](0007-answer-a-broken-message-and-keep-the-connection.md)).
