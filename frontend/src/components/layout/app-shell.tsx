"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useState } from "react";
import { LogOut, Menu, Search, UserRound } from "lucide-react";
import { Avatar, AvatarFallback } from "@/components/ui/avatar";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu, DropdownMenuContent, DropdownMenuGroup, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Sheet, SheetContent, SheetTitle } from "@/components/ui/sheet";
import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/ui/tooltip";
import { useLogout, useSession } from "@/hooks/use-session";
import { cn } from "@/lib/utils";
import { Logo } from "./logo";
import { NAV_FOOTER, NAV_MAIN, NAV_MOBILE, isActive, type NavItem } from "./nav-config";

/**
 * Responsive shell:
 *  - ≥1280px (xl): full dark sidebar with labels
 *  - 768–1279px (md–lg): icon rail sidebar with tooltips
 *  - <768px: sticky top bar + bottom tab bar + full menu sheet
 */
export function AppShell({ children }: { children: React.ReactNode }) {
  const [menuOpen, setMenuOpen] = useState(false);

  return (
    <div className="min-h-dvh bg-background">
      <DesktopSidebar />
      <div className="md:pl-[76px] xl:pl-[248px]">
        <TopBar onOpenMenu={() => setMenuOpen(true)} />
        <main className="mx-auto w-full max-w-[1400px] px-4 pt-4 pb-28 sm:px-6 md:pb-10 lg:px-8 animate-fade-up">
          {children}
        </main>
      </div>
      <MobileTabBar onOpenMenu={() => setMenuOpen(true)} />
      <MobileMenu open={menuOpen} onOpenChange={setMenuOpen} />
    </div>
  );
}

function SidebarLink({ item, compact, onNavigate }: { item: NavItem; compact?: boolean; onNavigate?: () => void }) {
  const pathname = usePathname();
  const active = isActive(pathname, item.href);
  const Icon = item.icon;
  const link = (
    <Link
      href={item.href}
      onClick={onNavigate}
      aria-current={active ? "page" : undefined}
      className={cn(
        "group flex h-11 items-center gap-3 rounded-xl px-3 text-[14.5px] font-medium transition-colors",
        active
          ? "bg-sidebar-primary text-sidebar-primary-foreground shadow-[0_6px_16px_-6px_oklch(0.56_0.21_285/0.7)]"
          : "text-sidebar-foreground/85 hover:bg-sidebar-accent hover:text-sidebar-accent-foreground",
        compact && "justify-center px-0",
      )}
    >
      <Icon className="size-[19px] shrink-0" />
      {!compact && <span className="truncate">{item.label}</span>}
    </Link>
  );
  if (!compact) return link;
  return (
    <Tooltip>
      <TooltipTrigger render={link} />
      <TooltipContent side="right">{item.label}</TooltipContent>
    </Tooltip>
  );
}

function DesktopSidebar() {
  return (
    <aside className="fixed inset-y-0 left-0 z-30 hidden flex-col bg-sidebar px-3 py-5 md:flex md:w-[76px] xl:w-[248px]">
      <Link href="/dashboard" className="mb-7 flex justify-center px-1 xl:justify-start xl:px-2">
        <Logo className="xl:hidden" compact />
        <Logo className="hidden xl:flex" />
      </Link>
      <nav aria-label="Điều hướng chính" className="no-scrollbar flex flex-1 flex-col gap-1 overflow-y-auto">
        {NAV_MAIN.map((item) => (
          <div key={item.href}>
            <div className="xl:hidden"><SidebarLink item={item} compact /></div>
            <div className="hidden xl:block"><SidebarLink item={item} /></div>
          </div>
        ))}
      </nav>
      <div className="mt-4 border-t border-sidebar-border pt-4">
        {NAV_FOOTER.map((item) => (
          <div key={item.href}>
            <div className="xl:hidden"><SidebarLink item={item} compact /></div>
            <div className="hidden xl:block"><SidebarLink item={item} /></div>
          </div>
        ))}
      </div>
    </aside>
  );
}

function TopBar({ onOpenMenu }: { onOpenMenu: () => void }) {
  const { data: user } = useSession();
  const logout = useLogout();
  const initial = (user?.displayName || user?.email || "?").trim().charAt(0).toUpperCase();

  return (
    <header className="sticky top-0 z-20 border-b border-border/60 bg-background/85 backdrop-blur supports-[backdrop-filter]:bg-background/70">
      <div className="mx-auto flex h-16 max-w-[1400px] items-center gap-3 px-4 sm:px-6 lg:px-8">
        <Link href="/dashboard" className="md:hidden" aria-label="Trang chủ">
          <Logo tone="dark" />
        </Link>

        <Link
          href="/vocabulary"
          className="hidden h-10 max-w-md flex-1 items-center gap-2 rounded-xl border border-border bg-card px-3.5 text-sm text-muted-foreground transition-colors hover:border-primary/40 md:flex"
        >
          <Search className="size-4" />
          Tra từ vựng, tìm bài học…
        </Link>

        <div className="ml-auto flex items-center gap-1.5">
          <DropdownMenu>
            <DropdownMenuTrigger
              render={
                <button
                  className="flex items-center gap-2 rounded-full p-0.5 pr-0.5 transition-colors hover:bg-muted sm:pr-3"
                  aria-label="Tài khoản"
                />
              }
            >
              <Avatar className="size-9">
                <AvatarFallback className="bg-sidebar text-sm font-semibold text-white">{initial}</AvatarFallback>
              </Avatar>
              <span className="hidden max-w-[140px] truncate text-sm font-medium sm:block">{user?.displayName}</span>
            </DropdownMenuTrigger>
            <DropdownMenuContent align="end" className="w-56">
              <DropdownMenuGroup>
                <DropdownMenuLabel className="truncate">{user?.email}</DropdownMenuLabel>
              </DropdownMenuGroup>
              <DropdownMenuSeparator />
              <DropdownMenuItem render={<Link href="/settings" />}>
                <UserRound /> Hồ sơ & cài đặt
              </DropdownMenuItem>
              <DropdownMenuItem variant="destructive" onClick={() => logout.mutate()}>
                <LogOut /> Đăng xuất
              </DropdownMenuItem>
            </DropdownMenuContent>
          </DropdownMenu>
          <Button variant="ghost" size="icon" className="md:hidden" onClick={onOpenMenu} aria-label="Mở menu">
            <Menu className="size-5" />
          </Button>
        </div>
      </div>
    </header>
  );
}

function MobileTabBar({ onOpenMenu }: { onOpenMenu: () => void }) {
  const pathname = usePathname();
  return (
    <nav
      aria-label="Điều hướng nhanh"
      className="safe-bottom fixed inset-x-0 bottom-0 z-30 border-t border-border bg-card/95 backdrop-blur md:hidden"
    >
      <ul className="grid grid-cols-5">
        {NAV_MOBILE.map((item) => {
          const active = isActive(pathname, item.href);
          const Icon = item.icon;
          return (
            <li key={item.href}>
              <Link
                href={item.href}
                aria-current={active ? "page" : undefined}
                className={cn(
                  "flex h-16 flex-col items-center justify-center gap-1 text-[11px] font-medium transition-colors",
                  active ? "text-primary" : "text-muted-foreground",
                )}
              >
                <span className={cn("grid h-7 w-12 place-items-center rounded-full transition-colors", active && "bg-primary-soft")}>
                  <Icon className="size-5" />
                </span>
                {item.label}
              </Link>
            </li>
          );
        })}
        <li>
          <button onClick={onOpenMenu} className="flex h-16 w-full flex-col items-center justify-center gap-1 text-[11px] font-medium text-muted-foreground">
            <span className="grid h-7 w-12 place-items-center rounded-full"><Menu className="size-5" /></span>
            Thêm
          </button>
        </li>
      </ul>
    </nav>
  );
}

function MobileMenu({ open, onOpenChange }: { open: boolean; onOpenChange: (o: boolean) => void }) {
  const close = () => onOpenChange(false);
  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="left" className="w-[84%] max-w-xs border-none bg-sidebar p-4 text-sidebar-foreground">
        <SheetTitle className="sr-only">Menu</SheetTitle>
        <div className="mb-5 px-1 pt-1"><Logo /></div>
        <nav className="flex flex-col gap-1">
          {[...NAV_MAIN, ...NAV_FOOTER].map((item) => (
            <SidebarLink key={item.href} item={item} onNavigate={close} />
          ))}
        </nav>
      </SheetContent>
    </Sheet>
  );
}
