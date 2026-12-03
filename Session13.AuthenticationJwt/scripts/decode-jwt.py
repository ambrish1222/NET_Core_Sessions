#!/usr/bin/env python3
"""Session 13 | slides 5-6 | Look inside a JWT: it is only Base64Url, NOT encrypted.

Usage:   python3 scripts/decode-jwt.py <token>
         python3 scripts/decode-jwt.py "$(cat token.txt)"

This DECODES the token. It does not VERIFY the signature (only the API, which has the key, can do that).
Never paste a real production token into an online decoder.
"""
import base64
import json
import sys
from datetime import datetime, timezone


def b64url_decode(part: str) -> bytes:
    return base64.urlsafe_b64decode(part + "=" * (-len(part) % 4))


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2

    token = sys.argv[1].strip()
    if token.lower().startswith("bearer "):
        token = token[7:]

    parts = token.split(".")
    if len(parts) != 3:
        print("Not a JWT: expected 3 parts separated by dots (header.payload.signature).")
        return 1

    header = json.loads(b64url_decode(parts[0]))
    payload = json.loads(b64url_decode(parts[1]))

    print("HEADER   (token type and signing algorithm)")
    print(json.dumps(header, indent=2))
    print("\nPAYLOAD  (the claims: readable by anyone who has the token)")
    print(json.dumps(payload, indent=2))

    for name in ("iat", "nbf", "exp"):
        if name in payload:
            moment = datetime.fromtimestamp(payload[name], tz=timezone.utc)
            print(f"  {name} = {payload[name]}  ->  {moment:%Y-%m-%d %H:%M:%S} UTC")

    if "exp" in payload:
        expired = datetime.now(timezone.utc).timestamp() >= payload["exp"]
        print("  status: " + ("EXPIRED" if expired else "not expired yet"))

    print(f"\nSIGNATURE ({len(parts[2])} characters of Base64Url): not decoded, it is binary. It protects integrity.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
