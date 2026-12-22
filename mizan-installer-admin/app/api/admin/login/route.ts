import { NextResponse } from "next/server";
import { checkLogin, COOKIE, newSession, sameOrigin } from "@/lib/auth";

// ভুল চেষ্টার সীমা: ৫ বার, তারপর ১৫ মিনিট বন্ধ
const attempts = new Map<string, { count: number; until: number }>();

export async function POST(request: Request) {
  if (!sameOrigin(request)) return NextResponse.json({ error: "অনুমতি নেই" }, { status: 403 });

  const ip = request.headers.get("x-forwarded-for")?.split(",")[0].trim() || "local";
  let entry = attempts.get(ip);
  if (!entry || entry.until < Date.now()) entry = { count: 0, until: Date.now() + 15 * 60_000 };
  if (entry.count >= 5) return NextResponse.json({ error: "অনেকবার ভুল হয়েছে, ১৫ মিনিট পরে চেষ্টা করুন" }, { status: 429 });

  const body = await request.json().catch(() => ({}));
  try {
    if (!checkLogin(String(body.password ?? ""), String(body.code ?? "").trim())) {
      entry.count++;
      attempts.set(ip, entry);
      await new Promise((r) => setTimeout(r, 1000));
      return NextResponse.json({ error: "পাসওয়ার্ড অথবা কোড ভুল" }, { status: 401 });
    }
    attempts.delete(ip);
    const session = newSession();
    const response = NextResponse.json({ ok: true });
    response.cookies.set(COOKIE, session.value, {
      httpOnly: true, sameSite: "strict", path: "/", maxAge: session.maxAge,
      secure: process.env.NODE_ENV === "production",
    });
    return response;
  } catch (error) {
    console.error(error);
    return NextResponse.json({ error: (error as Error).message }, { status: 500 });
  }
}
