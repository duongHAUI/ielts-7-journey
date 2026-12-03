import {
  BarChart3, BookOpen, ClipboardList, Headphones, Home, Languages, Map, Mic, PenLine, Settings, type LucideIcon,
} from "lucide-react";

export interface NavItem {
  href: string;
  label: string;
  icon: LucideIcon;
}

export const NAV_MAIN: NavItem[] = [
  { href: "/dashboard", label: "Trang chủ", icon: Home },
  { href: "/roadmap", label: "Lộ trình học", icon: Map },
  { href: "/vocabulary", label: "Từ vựng", icon: Languages },
  { href: "/listening", label: "Listening", icon: Headphones },
  { href: "/reading", label: "Reading", icon: BookOpen },
  { href: "/writing", label: "Writing", icon: PenLine },
  { href: "/speaking", label: "Speaking", icon: Mic },
  { href: "/tests", label: "Thi thử", icon: ClipboardList },
  { href: "/progress", label: "Thống kê", icon: BarChart3 },
];

export const NAV_FOOTER: NavItem[] = [{ href: "/settings", label: "Cài đặt", icon: Settings }];

/** Bottom bar on phones: the 4 most used destinations + "more" sheet. */
export const NAV_MOBILE: NavItem[] = [
  { href: "/dashboard", label: "Trang chủ", icon: Home },
  { href: "/roadmap", label: "Lộ trình", icon: Map },
  { href: "/writing", label: "Writing", icon: PenLine },
  { href: "/speaking", label: "Speaking", icon: Mic },
];

export function isActive(pathname: string, href: string) {
  return pathname === href || pathname.startsWith(`${href}/`);
}
