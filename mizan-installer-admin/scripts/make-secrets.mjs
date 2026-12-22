import { randomBytes } from "node:crypto";

const alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
const totp = [...randomBytes(32)].map((b) => alphabet[b % 32]).join("");

console.log(`ADMIN_PASSWORD=${randomBytes(15).toString("base64url")}`);
console.log(`SESSION_SECRET=${randomBytes(32).toString("hex")}`);
console.log(`TOTP_SECRET=${totp}`);
console.log(`\nGoogle Authenticator অ্যাপে "Enter a setup key" দিয়ে TOTP_SECRET টি যোগ করুন (Time based)।`);
