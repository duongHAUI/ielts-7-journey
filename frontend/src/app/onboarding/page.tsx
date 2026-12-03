"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Check, LogOut } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Logo } from "@/components/layout/logo";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { PlacementStep } from "@/components/onboarding/placement-step";
import { ProfileStep } from "@/components/onboarding/profile-step";
import { ResultStep } from "@/components/onboarding/result-step";
import { RoadmapStep } from "@/components/onboarding/roadmap-step";
import { useLogout, useSession, useSessionExpiryRedirect, sessionKey } from "@/hooks/use-session";
import { onboardingApi } from "@/lib/api/learning";
import { cn } from "@/lib/utils";

const STEPS = [
  { key: "profile", label: "Thông tin" },
  { key: "placement", label: "Kiểm tra" },
  { key: "result", label: "Kết quả" },
  { key: "roadmap", label: "Lộ trình" },
] as const;
type StepKey = (typeof STEPS)[number]["key"];

export default function OnboardingPage() {
  useSessionExpiryRedirect();
  const router = useRouter();
  const qc = useQueryClient();
  const session = useSession();
  const logout = useLogout();
  const state = useQuery({ queryKey: ["onboarding"], queryFn: onboardingApi.state });
  // Local override lets the learner move forward/back without waiting for a refetch.
  const [chosen, setStep] = useState<StepKey | null>(null);
  const serverStep = state.data?.step;
  const step: StepKey | null = chosen ?? (serverStep ? (serverStep === "done" ? "roadmap" : serverStep) : null);

  useEffect(() => {
    if (session.data?.onboardingCompleted) router.replace("/dashboard");
  }, [session.data, router]);

  const refresh = async (next: StepKey) => {
    await qc.invalidateQueries({ queryKey: ["onboarding"] });
    qc.removeQueries({ queryKey: ["onboarding", "analysis"] });
    setStep(next);
    window.scrollTo({ top: 0, behavior: "smooth" });
  };

  const current = STEPS.findIndex((s) => s.key === step);

  return (
    <div className="min-h-dvh bg-background">
      <header className="sticky top-0 z-20 h-16 border-b border-border/60 bg-background/90 backdrop-blur">
        <div className="mx-auto flex h-full max-w-5xl items-center gap-4 px-4 sm:px-6">
          <Logo tone="dark" />
          <ol className="mx-auto hidden items-center gap-2 md:flex" aria-label="Các bước">
            {STEPS.map((s, i) => (
              <li key={s.key} className="flex items-center gap-2">
                <span className={cn("grid size-7 place-items-center rounded-full text-xs font-bold",
                  i < current ? "bg-success text-white" : i === current ? "bg-primary text-primary-foreground" : "bg-muted text-muted-foreground")}>
                  {i < current ? <Check className="size-4" /> : i + 1}
                </span>
                <span className={cn("text-sm", i === current ? "font-semibold" : "text-muted-foreground")}>{s.label}</span>
                {i < STEPS.length - 1 && <span className="mx-1 h-px w-8 bg-border" />}
              </li>
            ))}
          </ol>
          <Button variant="ghost" size="sm" className="ml-auto md:ml-0" onClick={() => logout.mutate()}>
            <LogOut /> <span className="hidden sm:inline">Đăng xuất</span>
          </Button>
        </div>
        {current >= 0 && (
          <div className="h-1 bg-muted md:hidden">
            <div className="h-full bg-primary transition-all" style={{ width: `${((current + 1) / STEPS.length) * 100}%` }} />
          </div>
        )}
      </header>

      <main className="mx-auto max-w-5xl px-4 pt-6 pb-16 sm:px-6 sm:pt-10">
        {state.isError ? (
          <ErrorState error={state.error} onRetry={() => state.refetch()} />
        ) : !state.data || !step ? (
          <PageSkeleton />
        ) : (
          <div key={step} className="animate-fade-up">
            {step === "profile" && <ProfileStep onDone={() => refresh("placement")} />}
            {step === "placement" && <PlacementStep state={state.data} onDone={() => refresh("result")} />}
            {step === "result" && <ResultStep onNext={() => setStep("roadmap")} onRetake={() => setStep("placement")} />}
            {step === "roadmap" && (
              <RoadmapStep
                onConfirmed={async () => {
                  await qc.invalidateQueries({ queryKey: sessionKey });
                  router.replace("/dashboard");
                }}
              />
            )}
          </div>
        )}
      </main>
    </div>
  );
}
