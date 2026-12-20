#!/usr/bin/env python3
"""Create a short-lived local demo JWT. Set JWT_SIGNING_KEY before running."""
import os, json, time, base64, hmac, hashlib, argparse

def b64(data): return base64.urlsafe_b64encode(data).rstrip(b'=').decode()
p = argparse.ArgumentParser()
p.add_argument('--user', choices=['student', 'admin'], default='student')
p.add_argument('--minutes', type=int, default=30)
a = p.parse_args()
secret = os.environ.get('JWT_SIGNING_KEY', '')
if len(secret.encode()) < 32: raise SystemExit('Set JWT_SIGNING_KEY to a random value of at least 32 bytes.')
now = int(time.time())
header = b64(json.dumps({'alg':'HS256','typ':'JWT'}, separators=(',',':')).encode())
payload = b64(json.dumps({'iss':'SCM-4020','aud':'SCM-4020-Clients','sub':a.user,'name':a.user,'role':'Admin' if a.user=='admin' else 'User','iat':now,'nbf':now,'exp':now+a.minutes*60}, separators=(',',':')).encode())
unsigned = f'{header}.{payload}'
sig = b64(hmac.new(secret.encode(), unsigned.encode(), hashlib.sha256).digest())
print(f'{unsigned}.{sig}')
