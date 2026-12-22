import { connection } from "next/server";
import { readConfig } from "@/lib/github";

// ইন্সটলার এই ঠিকানা থেকে তালিকা পড়ে
export async function GET() {
  await connection(); // বিল্ডের সময় নয়, অনুরোধের সময় চলবে
  try {
    const { config, sha } = await readConfig(60);
    // GitHub এ ফাইল না থাকলে ত্রুটি, যাতে ইন্সটলার ব্যাকআপ ব্যবহার করে
    if (!sha) return Response.json({ error: "config.json নেই" }, { status: 503 });
    return Response.json(config, { headers: { "Cache-Control": "no-store" } });
  } catch (error) {
    console.error(error);
    return Response.json({ error: "তালিকা পাওয়া যাচ্ছে না" }, { status: 502 });
  }
}
