"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { AppShell } from "@/components/layout/app-shell";
import { PageSkeleton } from "@/components/shared/feedback";
import { useSession, useSessionExpiryRedirect } from "@/hooks/use-session";

export default function AppLayout({ children }: { children: React.ReactNode }) {
  useSessionExpiryRedirect();
  const router = useRouter();
  const { data: user, isPending, isError } = useSession();

  useEffect(() => {
    if (isError) router.replace("/login");
    else if (user && !user.onboardingCompleted) router.replace("/onboarding");
  }, [user, isError, router]);

  return <AppShell>{isPending || !user || !user.onboardingCompleted ? <PageSkeleton /> : children}</AppShell>;
}
