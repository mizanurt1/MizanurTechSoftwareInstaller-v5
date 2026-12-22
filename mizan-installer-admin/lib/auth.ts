import "server-only";
import { createHmac, createHash, timingSafeEqual } from "node:crypto";
import { cookies } from "next/headers";

export const COOKIE = "mt_admin";
const HOURS = 8;

function env(name: "ADMIN_PASSWORD" | "SESSION_SECRET" | "TOTP_SECRET", min: number) {
  const value = process.env[name];
  if (!value || value.length < min) throw new Error(`${name} সেট করা নেই অথবা খুব ছোট`);
  return value;
}

const same = (a: string, b: string) =>
  timingSafeEqual(createHash("sha256").update(a).digest(), createHash("sha256").update(b).digest());

export function totpCode(secret: string, step: number) {
  const alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
  let bits = "";
  for (const c of secret.toUpperCase().replace(/[^A-Z2-7]/g, "")) bits += alphabet.indexOf(c).toString(2).padStart(5, "0");
  const key = Buffer.from((bits.match(/.{8}/g) ?? []).map((b) => parseInt(b, 2)));
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(step));
  const mac = createHmac("sha1", key).update(counter).digest();
  const offset = mac[mac.length - 1] & 0xf;
  return String((mac.readUInt32BE(offset) & 0x7fffffff) % 1_000_000).padStart(6, "0");
}

export function checkLogin(password: string, code: string) {
  const now = Math.floor(Date.now() / 30000);
  const secret = env("TOTP_SECRET", 16);
  const passwordOk = same(password, env("ADMIN_PASSWORD", 12));
  const codeOk = [-1, 0, 1].some((d) => same(code, totpCode(secret, now + d)));
  return passwordOk && codeOk;
}

// পাসওয়ার্ড বদলালে পুরনো সব লগইন বাতিল হয়
const sign = (expires: number) =>
  createHmac("sha256", env("SESSION_SECRET", 32)).update(`${expires}:${env("ADMIN_PASSWORD", 12)}`).digest("hex");

export function newSession() {
  const expires = Date.now() + HOURS * 3600_000;
  return { value: `${expires}.${sign(expires)}`, maxAge: HOURS * 3600 };
}

export async function isLoggedIn() {
  const value = (await cookies()).get(COOKIE)?.value ?? "";
  const [expires, signature] = value.split(".");
  return Number(expires) > Date.now() && !!signature && same(signature, sign(Number(expires)));
}

/** অন্য সাইট থেকে পাঠানো অনুরোধ আটকানো */
export function sameOrigin(request: Request) {
  const origin = request.headers.get("origin");
  const host = request.headers.get("x-forwarded-host") ?? request.headers.get("host");
  try { return !!origin && new URL(origin).host === host; } catch { return false; }
}
