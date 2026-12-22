import { revalidatePath } from "next/cache";
import { isLoggedIn, sameOrigin } from "@/lib/auth";
import { ConflictError, readConfig, writeConfig } from "@/lib/github";
import { validate } from "@/lib/validate";

const fail = (error: string, status: number) => Response.json({ error }, { status });

export async function GET() {
  try {
    if (!(await isLoggedIn())) return fail("লগইন করুন", 401);
    return Response.json(await readConfig(0));
  } catch (error) {
    return fail((error as Error).message, 502);
  }
}

export async function PUT(request: Request) {
  try {
    if (!sameOrigin(request) || !(await isLoggedIn())) return fail("লগইন করুন", 401);
    const body = await request.json().catch(() => null);
    const errors = validate(body?.config);
    if (errors.length) return fail(errors.join("\n"), 400);
    const sha = await writeConfig(body.config, body.sha ?? null);
    revalidatePath("/api/installer/config");
    return Response.json({ sha });
  } catch (error) {
    return fail((error as Error).message, error instanceof ConflictError ? 409 : 502);
  }
}
