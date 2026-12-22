export type Link = { text: string; url: string; color?: string };
export type Port = {
  port: number; protocol: "TCP" | "UDP"; scope: "localsubnet" | "any";
  ruleName: string; urlReservation: boolean; urlPath: string;
};
export type ProgramRule = { path: string; direction: "in" | "out" | "both"; scope: "localsubnet" | "any"; ruleName?: string };
export type Software = {
  name: string; description?: string; image?: string; enabled?: boolean;
  type: "msi" | "exe" | "zip" | "settings";
  version?: string; url?: string; sha256?: string; arguments?: string;
  installDir?: string; exeName?: string; launchAfterInstall?: boolean;
  reviewVideo?: string; driveLink?: string;
  ports?: Port[]; firewallPrograms?: ProgramRule[];
  defenderExclusions?: string[]; removeDefenderExclusions?: string[]; removeFirewallRules?: string[];
};
export type Config = {
  banner: { title?: string; subtitle?: string; image?: string; links?: Link[] };
  notice?: string;
  installer?: { version?: string; url?: string; sha256?: string };
  software: Software[];
};
