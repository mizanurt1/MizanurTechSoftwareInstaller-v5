"use client";

import { useCallback, useEffect, useState } from "react";
import type { Config, Port, ProgramRule, Software } from "@/lib/types";

type Asset = { label: string; url: string; sha256: string; version: string };
type Keyed = Software & { _key: string };

let counter = 0;
const key = () => `k${++counter}`;

function Field({ label, value, onChange, hint, type = "text" }: {
  label: string; value: string | number | undefined; onChange: (v: string) => void; hint?: string; type?: string;
}) {
  return (
    <label>
      {label}
      <input type={type} value={value ?? ""} placeholder={hint} onChange={(e) => onChange(e.target.value)} />
    </label>
  );
}

function Check({ label, checked, onChange }: { label: string; checked: boolean; onChange: (v: boolean) => void }) {
  return (
    <label className="check">
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} />
      {label}
    </label>
  );
}

function Select({ label, value, options, onChange }: { label: string; value: string; options: string[]; onChange: (v: string) => void }) {
  return (
    <label>
      {label}
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        {options.map((o) => <option key={o} value={o}>{o}</option>)}
      </select>
    </label>
  );
}

// প্রতি লাইনে একটি করে
function Lines({ label, value, onChange, hint }: { label: string; value?: string[]; onChange: (v: string[]) => void; hint?: string }) {
  return (
    <label>
      {label}
      <textarea rows={2} placeholder={hint} value={(value ?? []).join("\n")} onChange={(e) => onChange(e.target.value.split("\n"))} />
    </label>
  );
}

const clean = (list?: string[]) => (list ?? []).map((s) => s.trim()).filter(Boolean);

export default function Admin() {
  const [loggedIn, setLoggedIn] = useState<boolean | null>(null);
  const [password, setPassword] = useState("");
  const [code, setCode] = useState("");
  const [config, setConfig] = useState<Config | null>(null);
  const [list, setList] = useState<Keyed[]>([]);
  const [sha, setSha] = useState<string | null>(null);
  const [assets, setAssets] = useState<Asset[]>([]);
  const [message, setMessage] = useState("");
  const [dirty, setDirty] = useState(false);
  const [busy, setBusy] = useState(false);
  const [opened, setOpened] = useState<Record<string, boolean>>({});

  const load = useCallback(async () => {
    const res = await fetch("/api/admin/config", { cache: "no-store" });
    const data = await res.json();
    if (res.status === 401) return setLoggedIn(false);
    setLoggedIn(true);
    if (!res.ok) return setMessage(data.error);
    setConfig(data.config);
    setList(data.config.software.map((s: Software) => ({ ...s, _key: key() })));
    setSha(data.sha);
    setDirty(false);
    if (!data.sha) setMessage("GitHub এ এখনো config.json নেই। দেখে নিয়ে \"সেভ করুন\" চাপুন।");
    const a = await fetch("/api/admin/assets", { cache: "no-store" });
    if (a.ok) setAssets(await a.json());
  }, []);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    const warn = (e: BeforeUnloadEvent) => { if (dirty) e.preventDefault(); };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  async function login(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true);
    const res = await fetch("/api/admin/login", { method: "POST", body: JSON.stringify({ password, code }) });
    setBusy(false);
    if (!res.ok) return setMessage((await res.json()).error);
    setMessage("");
    setPassword("");
    setCode("");
    // সেশন শেষে আবার লগইন করলে না-সেভ করা লেখা যেন না হারায়
    if (config && dirty) setLoggedIn(true);
    else await load();
  }

  if (loggedIn === null) return <main>লোড হচ্ছে...</main>;

  if (!loggedIn)
    return (
      <main className="login">
        <section>
          <h2>অ্যাডমিন লগইন</h2>
          {message && <div className="message">{message}</div>}
          <form onSubmit={login}>
            <Field label="পাসওয়ার্ড" type="password" value={password} onChange={setPassword} />
            <Field label="Authenticator অ্যাপের ৬ সংখ্যার কোড" value={code} onChange={setCode} />
            <button disabled={busy}>প্রবেশ করুন</button>
          </form>
        </section>
      </main>
    );

  if (!config) return <main><div className="message">{message || "লোড হচ্ছে..."}</div></main>;

  const edit = (patch: Partial<Config>) => { setConfig({ ...config, ...patch }); setDirty(true); };
  const editList = (next: Keyed[]) => { setList(next); setDirty(true); };
  const update = (i: number, patch: Partial<Software>) => editList(list.map((s, n) => (n === i ? { ...s, ...patch } : s)));
  const move = (i: number, by: number) => {
    const next = [...list];
    [next[i], next[i + by]] = [next[i + by], next[i]];
    editList(next);
  };
  const banner = config.banner;
  const links = banner.links ?? [];
  const setLinks = (next: typeof links) => edit({ banner: { ...banner, links: next } });
  const installer = config.installer ?? {};

  async function save() {
    setBusy(true);
    setMessage("সেভ হচ্ছে...");
    const software = list.map(({ _key, ...s }) => ({
      ...s,
      defenderExclusions: clean(s.defenderExclusions),
      removeDefenderExclusions: clean(s.removeDefenderExclusions),
      removeFirewallRules: clean(s.removeFirewallRules),
    }));
    const res = await fetch("/api/admin/config", { method: "PUT", body: JSON.stringify({ config: { ...config, software }, sha }) });
    const data = await res.json();
    setBusy(false);
    if (res.status === 401) setLoggedIn(false);
    if (!res.ok) return setMessage(data.error);
    setSha(data.sha);
    setDirty(false);
    setMessage("GitHub এ সেভ হয়েছে। ১-২ মিনিটের মধ্যে ইন্সটলারে দেখাবে।");
  }

  return (
    <>
      <header>
        <h1>মিজানুর টেক ইন্সটলার অ্যাডমিন</h1>
        <button className="green" onClick={save} disabled={busy || (!dirty && !!sha)}>সেভ করুন</button>
        <button className="gray" onClick={async () => { await fetch("/api/admin/logout", { method: "POST" }); location.reload(); }}>লগআউট</button>
      </header>
      <main>
        {message && <div className="message">{message}</div>}

        <details>
          <summary>ব্যানার, নোটিশ ও সোশ্যাল লিংক</summary>
          <div className="grid">
            <Field label="শিরোনাম" value={banner.title} onChange={(v) => edit({ banner: { ...banner, title: v } })} />
            <Field label="ছোট লেখা" value={banner.subtitle} onChange={(v) => edit({ banner: { ...banner, subtitle: v } })} />
            <Field label="ব্যানার ছবি (https লিংক, 1640x360)" value={banner.image} onChange={(v) => edit({ banner: { ...banner, image: v } })} />
            <Field label="নোটিশ" value={config.notice} onChange={(v) => edit({ notice: v })} />
          </div>
          <h3>লিংক বাটন</h3>
          {links.map((l, i) => (
            <div className="grid row" key={i}>
              <Field label="লেখা" value={l.text} onChange={(v) => setLinks(links.map((x, n) => (n === i ? { ...x, text: v } : x)))} />
              <Field label="লিংক" value={l.url} hint="https://" onChange={(v) => setLinks(links.map((x, n) => (n === i ? { ...x, url: v.trim() } : x)))} />
              <Field label="রং" value={l.color} hint="#CC0000" onChange={(v) => setLinks(links.map((x, n) => (n === i ? { ...x, color: v } : x)))} />
              <div className="actions"><button className="red" onClick={() => setLinks(links.filter((_, n) => n !== i))}>মুছুন</button></div>
            </div>
          ))}
          <button onClick={() => setLinks([...links, { text: "", url: "", color: "#2563EB" }])}>+ লিংক</button>
        </details>

        {list.map((s, i) => {
          const ports = s.ports ?? [];
          const programs = s.firewallPrograms ?? [];
          const setPort = (n: number, patch: Partial<Port>) => update(i, { ports: ports.map((p, x) => (x === n ? { ...p, ...patch } : p)) });
          const setProgram = (n: number, patch: Partial<ProgramRule>) =>
            update(i, { firewallPrograms: programs.map((p, x) => (x === n ? { ...p, ...patch } : p)) });
          return (
            <details
              key={s._key}
              open={!!opened[s._key]}
              onToggle={(e) => {
                const isOpen = e.currentTarget.open;
                setOpened((o) => ({ ...o, [s._key]: isOpen }));
              }}
            >
              <summary>
                {s.name || "নতুন সফটওয়্যার"} {s.type !== "settings" && s.version ? `v${s.version}` : ""} {s.enabled === false ? "(লুকানো)" : ""}
              </summary>
              <div className="grid">
                <Field label="নাম" value={s.name} onChange={(v) => update(i, { name: v })} />
                <Field label="বিবরণ" value={s.description} onChange={(v) => update(i, { description: v })} />
                <Field label="ছবি (https লিংক)" value={s.image} onChange={(v) => update(i, { image: v.trim() })} />
                <Select label="ধরন" value={s.type} options={["msi", "exe", "zip", "settings"]} onChange={(v) => update(i, { type: v as Software["type"] })} />
              </div>
              <Check label="ইন্সটলারে দেখাবে" checked={s.enabled !== false} onChange={(v) => update(i, { enabled: v })} />

              {s.type !== "settings" && (
                <>
                  <h3>ডাউনলোড</h3>
                  <label>
                    GitHub Release থেকে বেছে নিন
                    <select
                      value=""
                      onChange={(e) => {
                        const a = assets.find((x) => x.url === e.target.value);
                        if (a) update(i, { url: a.url, sha256: a.sha256, version: a.version || s.version });
                      }}
                    >
                      <option value="">{assets.length ? "ফাইল বাছুন..." : "কোনো Release পাওয়া যায়নি"}</option>
                      {assets.map((a) => <option key={a.url} value={a.url}>{a.label}</option>)}
                    </select>
                  </label>
                  <div className="grid">
                    <Field label="ভার্সন" value={s.version} onChange={(v) => update(i, { version: v.trim() })} />
                    <Field label="ডাউনলোড লিংক" value={s.url} onChange={(v) => update(i, { url: v.trim() })} />
                    <Field label="sha256" value={s.sha256} onChange={(v) => update(i, { sha256: v.trim() })} />
                    <Field label="exe এর নাম (নামের থেকে আলাদা হলে)" value={s.exeName} onChange={(v) => update(i, { exeName: v })} />
                    <Field label="ইন্সটল ফোল্ডার (ফাঁকা = ডিফল্ট)" value={s.installDir} onChange={(v) => update(i, { installDir: v })} />
                    <Field label="ইন্সটলার প্যারামিটার" value={s.arguments} onChange={(v) => update(i, { arguments: v })} />
                  </div>
                  <Check label="ইন্সটলের পর চালু হবে" checked={!!s.launchAfterInstall} onChange={(v) => update(i, { launchAfterInstall: v })} />
                </>
              )}

              <h3>কাস্টমারের জন্য লিংক</h3>
              <div className="grid">
                <Field label="রিভিউ ভিডিও (YouTube)" value={s.reviewVideo} hint="https://" onChange={(v) => update(i, { reviewVideo: v.trim() })} />
                <Field label="Google Drive লিংক" value={s.driveLink} hint="https://" onChange={(v) => update(i, { driveLink: v.trim() })} />
              </div>

              <h3>পোর্ট</h3>
              {ports.map((p, n) => (
                <div className="grid row" key={n}>
                  <Field label="পোর্ট" type="number" value={p.port || ""} onChange={(v) => setPort(n, { port: Number(v) })} />
                  <Select label="Protocol" value={p.protocol ?? "TCP"} options={["TCP", "UDP"]} onChange={(v) => setPort(n, { protocol: v as Port["protocol"] })} />
                  <Select label="কোথা থেকে" value={p.scope ?? "localsubnet"} options={["localsubnet", "any"]} onChange={(v) => setPort(n, { scope: v as Port["scope"] })} />
                  <Field label="Rule এর নাম" value={p.ruleName} onChange={(v) => setPort(n, { ruleName: v })} />
                  <Check label="URL reservation" checked={!!p.urlReservation} onChange={(v) => setPort(n, { urlReservation: v })} />
                  <Field label="urlPath" value={p.urlPath} hint="imageTransfer/" onChange={(v) => setPort(n, { urlPath: v.trim() })} />
                  <div className="actions"><button className="red" onClick={() => update(i, { ports: ports.filter((_, x) => x !== n) })}>মুছুন</button></div>
                </div>
              ))}
              <button onClick={() => update(i, { ports: [...ports, { port: 0, protocol: "TCP", scope: "localsubnet", ruleName: "", urlReservation: false, urlPath: "" }] })}>+ পোর্ট</button>

              <h3>ফায়ারওয়াল অনুমতি পাবে</h3>
              {programs.map((p, n) => (
                <div className="grid row" key={n}>
                  <Field label="exe এর পথ" value={p.path} hint="{installDir}\App.exe" onChange={(v) => setProgram(n, { path: v })} />
                  <Select label="দিক" value={p.direction ?? "in"} options={["in", "out", "both"]} onChange={(v) => setProgram(n, { direction: v as ProgramRule["direction"] })} />
                  <Select label="কোথা থেকে" value={p.scope ?? "localsubnet"} options={["localsubnet", "any"]} onChange={(v) => setProgram(n, { scope: v as ProgramRule["scope"] })} />
                  <div className="actions"><button className="red" onClick={() => update(i, { firewallPrograms: programs.filter((_, x) => x !== n) })}>মুছুন</button></div>
                </div>
              ))}
              <button onClick={() => update(i, { firewallPrograms: [...programs, { path: "{installDir}\\", direction: "in", scope: "localsubnet" }] })}>+ প্রোগ্রাম</button>

              <h3>Defender ও পরিষ্কার করা (প্রতি লাইনে একটি)</h3>
              <Lines label="স্ক্যান থেকে বাদ যাবে" value={s.defenderExclusions} hint={"{installDir}\n%ProgramFiles%\\Adobe\\Adobe Photoshop 2025"} onChange={(v) => update(i, { defenderExclusions: v })} />
              <Lines label="আবার স্ক্যানে ফিরবে" value={s.removeDefenderExclusions} onChange={(v) => update(i, { removeDefenderExclusions: v })} />
              <Lines label="মুছে ফেলার Firewall rule এর নাম" value={s.removeFirewallRules} onChange={(v) => update(i, { removeFirewallRules: v })} />

              <div className="actions">
                <button className="gray" disabled={i === 0} onClick={() => move(i, -1)}>↑ উপরে</button>
                <button className="gray" disabled={i === list.length - 1} onClick={() => move(i, 1)}>↓ নিচে</button>
                <button className="red" onClick={() => confirm(`"${s.name}" মুছবেন?`) && editList(list.filter((_, n) => n !== i))}>সফটওয়্যার মুছুন</button>
              </div>
            </details>
          );
        })}

        <div className="actions" style={{ marginBottom: 12 }}>
          <button
            onClick={() => {
              const added: Keyed = { _key: key(), name: "", type: "msi", version: "1.0.0", enabled: true, defenderExclusions: [] };
              setOpened((o) => ({ ...o, [added._key]: true }));
              editList([...list, added]);
            }}
          >
            + নতুন সফটওয়্যার
          </button>
        </div>

        <details>
          <summary>ইন্সটলারের নিজের আপডেট</summary>
          <div className="grid">
            <Field label="ভার্সন" value={installer.version} onChange={(v) => edit({ installer: { ...installer, version: v.trim() } })} />
            <Field label="exe ডাউনলোড লিংক" value={installer.url} onChange={(v) => edit({ installer: { ...installer, url: v.trim() } })} />
            <Field label="sha256" value={installer.sha256} onChange={(v) => edit({ installer: { ...installer, sha256: v.trim() } })} />
          </div>
        </details>
      </main>
    </>
  );
}
