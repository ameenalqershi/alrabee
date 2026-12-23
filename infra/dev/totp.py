#!/usr/bin/env python3
"""Prints the current 6-digit staff sign-in code for a hex TOTP seed (local development only)."""
import hashlib, hmac, struct, sys, time
seed = bytes.fromhex(sys.argv[1]); c = int(time.time() // 30)
h = hmac.new(seed, struct.pack('>Q', c), hashlib.sha1).digest(); o = h[-1] & 15
print('%06d' % ((struct.unpack('>I', h[o:o + 4])[0] & 0x7fffffff) % 1000000))
