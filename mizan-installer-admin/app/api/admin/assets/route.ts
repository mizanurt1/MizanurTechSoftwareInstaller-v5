import { isLoggedIn } from "@/lib/auth";
import { listAssets } from "@/lib/github";

export async function GET() {
  try {
    if (!(await isLoggedIn())) return Response.json({ error: "লগইন করুন" }, { status: 401 });
    return Response.json(await listAssets());
  } catch (error) {
    return Response.json({ error: (error as Error).message }, { status: 502 });
  }
}
