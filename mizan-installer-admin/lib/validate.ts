// ইন্সটলার যে নিয়মে যাচাই করে, সেভ করার আগে এখানেও সেই নিয়ম
const FORBIDDEN = /["'‘’‚‛*?<>|\r\n\0]/;
const isHttps = (u: unknown) => typeof u === "string" && /^https:\/\/[^\s]+$/i.test(u);
const badName = (n: string) => !n || n !== n.trim() || n.endsWith(".") || FORBIDDEN.test(n) || /[\\/:]/.test(n);

export function validate(config: any): string[] {
  const errors: string[] = [];
  if (!config || typeof config !== "object" || !Array.isArray(config.software) || typeof config.banner !== "object" || !config.banner)
    return ["config এর গঠন ঠিক নয়"];

  const optionalUrl = (value: unknown, label: string) => {
    if (value && !isHttps(value)) errors.push(`${label}: লিংক https:// দিয়ে শুরু হতে হবে`);
  };
  const hash = (value: unknown, label: string) => {
    if (value && !/^(sha256:)?[0-9a-f]{64}$/i.test(String(value).trim())) errors.push(`${label}: sha256 ঠিক নয়`);
  };

  (config.banner.links ?? []).forEach((l: any) => optionalUrl(l?.url, `ব্যানার "${l?.text}"`));
  const installer = config.installer;
  if (installer) {
    optionalUrl(installer.url, "ইন্সটলার আপডেট");
    hash(installer.sha256, "ইন্সটলার আপডেট");
    if (installer.url && !installer.sha256) errors.push("ইন্সটলার আপডেট: sha256 দিতেই হবে");
  }

  const names = new Set<string>();
  for (const s of config.software) {
    const label = s?.name || "(নামহীন সফটওয়্যার)";
    if (!s || typeof s.name !== "string" || badName(s.name)) { errors.push(`${label}: নাম ঠিক নয়`); continue; }
    if (names.has(s.name.toLowerCase())) errors.push(`${label}: একই নাম দুইবার`);
    names.add(s.name.toLowerCase());
    if (s.exeName && badName(s.exeName)) errors.push(`${label}: exeName ঠিক নয়`);
    if (!["msi", "exe", "zip", "settings"].includes(s.type)) errors.push(`${label}: type ঠিক নয়`);
    if (s.type !== "settings" && s.enabled !== false) {
      if (!String(s.version ?? "").trim()) errors.push(`${label}: version দিন`);
      if (!isHttps(s.url)) errors.push(`${label}: ডাউনলোডের https লিংক দিন`);
    }
    hash(s.sha256, label);
    optionalUrl(s.reviewVideo, `${label} রিভিউ ভিডিও`);
    optionalUrl(s.driveLink, `${label} ড্রাইভ লিংক`);
    if (s.image && /^http:/i.test(s.image)) errors.push(`${label}: ছবির লিংক https হতে হবে`);

    for (const p of s.ports ?? []) {
      if (!Number.isInteger(p?.port) || p.port < 1 || p.port > 65535) errors.push(`${label}: পোর্ট 1 থেকে 65535`);
      if (!/^([A-Za-z0-9_-]+\/)*$/.test(p?.urlPath ?? "")) errors.push(`${label}: urlPath এর শেষে / দিন`);
      if (p?.ruleName && (FORBIDDEN.test(p.ruleName) || p.ruleName.includes("\\"))) errors.push(`${label}: rule এর নাম ঠিক নয়`);
    }
    for (const r of s.firewallPrograms ?? [])
      if (!/\.exe$/i.test(r?.path ?? "")) errors.push(`${label}: ফায়ারওয়াল প্রোগ্রামের পথ .exe দিয়ে শেষ হবে`);
    for (const folder of s.defenderExclusions ?? [])
      if (/^[a-z]:\\?$/i.test(folder) || /^%?[a-z]:?\\windows/i.test(folder) || folder.includes("*"))
        errors.push(`${label}: এই ফোল্ডার বাদ দেওয়া যাবে না: ${folder}`);
  }
  return errors;
}
