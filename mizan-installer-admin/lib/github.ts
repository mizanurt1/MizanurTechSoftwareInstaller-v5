import "server-only";
import defaults from "@/data/default-config.json";
import type { Config } from "./types";

const API = process.env.GITHUB_API_URL || "https://api.github.com";

function repo() {
  const { GITHUB_OWNER, GITHUB_REPO } = process.env;
  if (!GITHUB_OWNER || !GITHUB_REPO) throw new Error("GITHUB_OWNER / GITHUB_REPO সেট করা নেই");
  return `${API}/repos/${GITHUB_OWNER}/${GITHUB_REPO}`;
}

function headers() {
  const h: Record<string, string> = { Accept: "application/vnd.github+json", "X-GitHub-Api-Version": "2022-11-28" };
  if (process.env.GITHUB_TOKEN) h.Authorization = `Bearer ${process.env.GITHUB_TOKEN}`;
  return h;
}

const branch = () => process.env.GITHUB_BRANCH || "main";

export class ConflictError extends Error {}

/** revalidate = 0 মানে সবসময় টাটকা (অ্যাডমিনের জন্য) */
export async function readConfig(revalidate: number): Promise<{ config: Config; sha: string | null }> {
  const res = await fetch(`${repo()}/contents/config.json?ref=${encodeURIComponent(branch())}`, {
    headers: headers(),
    ...(revalidate ? { next: { revalidate } } : { cache: "no-store" as const }),
  });
  // repo তে এখনো config.json না থাকলে শুরুর তালিকা
  if (res.status === 404) return { config: defaults as unknown as Config, sha: null };
  if (!res.ok) throw new Error(`GitHub থেকে পড়া যায়নি (${res.status})`);
  const file = await res.json();
  const text = Buffer.from(file.content, "base64").toString("utf8").replace(/^\uFEFF/, "");
  return { config: JSON.parse(text), sha: file.sha };
}

export async function writeConfig(config: Config, sha: string | null): Promise<string> {
  const res = await fetch(`${repo()}/contents/config.json`, {
    method: "PUT",
    headers: headers(),
    cache: "no-store",
    body: JSON.stringify({
      message: "config.json: অ্যাডমিন প্যানেল থেকে আপডেট",
      content: Buffer.from(JSON.stringify(config, null, 2) + "\n", "utf8").toString("base64"),
      branch: branch(),
      ...(sha ? { sha } : {}),
    }),
  });
  if (res.status === 409 || res.status === 422)
    throw new ConflictError("অন্য জায়গা থেকে config.json বদলেছে। পেজ রিফ্রেশ করে আবার করুন।");
  if (!res.ok) throw new Error(`GitHub এ সেভ হয়নি (${res.status}) - টোকেনের অনুমতি দেখুন`);
  return (await res.json()).content.sha;
}

export async function listAssets() {
  const res = await fetch(`${repo()}/releases?per_page=50`, { headers: headers(), cache: "no-store" });
  if (!res.ok) throw new Error(`Release তালিকা আনা যায়নি (${res.status})`);
  const releases: any[] = await res.json();
  return releases
    .filter((r) => !r.draft)
    .flatMap((r) =>
      r.assets.map((a: any) => ({
        label: `${r.tag_name} / ${a.name}`,
        url: a.browser_download_url as string,
        sha256: String(a.digest ?? "").replace(/^sha256:/, ""),
        version: (String(r.tag_name).match(/\d+(\.\d+)+/) ?? [""])[0],
      })),
    );
}
