"use client";

import Link from "next/link";
import { Suspense, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { ArrowRight, Loader2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { FormError, PasswordField, TextField } from "@/components/shared/form";
import { ApiError, api } from "@/lib/api/client";
import type { SessionUser } from "@/lib/api/types";
import { sessionKey } from "@/hooks/use-session";

export default function LoginPage() {
  return (
    <Suspense>
      <LoginForm />
    </Suspense>
  );
}

function safeNext(next: string | null) {
  return next && next.startsWith("/") && !next.startsWith("//") ? next : null;
}

function LoginForm() {
  const router = useRouter();
  const params = useSearchParams();
  const qc = useQueryClient();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<Record<string, string>>({});

  const login = useMutation({
    mutationFn: () => api.post<SessionUser>("/auth/login", { email, password, rememberMe: true }),
    onSuccess: (user) => {
      qc.setQueryData(sessionKey, user);
      router.replace(user.onboardingCompleted ? (safeNext(params.get("next")) ?? "/dashboard") : "/onboarding");
      router.refresh();
    },
  });

  function submit(e: React.FormEvent) {
    e.preventDefault();
    const errs: Record<string, string> = {};
    if (!/^\S+@\S+\.\S+$/.test(email.trim())) errs.email = "Vui lòng nhập email hợp lệ.";
    if (!password) errs.password = "Vui lòng nhập mật khẩu.";
    setErrors(errs);
    if (Object.keys(errs).length === 0) login.mutate();
  }

  const serverError = login.error instanceof ApiError ? login.error.message : login.error ? "Đã có lỗi xảy ra." : null;

  return (
    <div className="space-y-7">
      <div className="space-y-2">
        <h1 className="text-[1.75rem] font-bold">Chào mừng trở lại 👋</h1>
        <p className="text-muted-foreground">Đăng nhập để tiếp tục hành trình IELTS của bạn.</p>
      </div>

      {params.get("expired") && !login.isPending && !serverError && (
        <div className="rounded-xl border border-warning/30 bg-warning/10 px-3.5 py-2.5 text-sm">
          Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.
        </div>
      )}

      <form onSubmit={submit} className="space-y-4" noValidate>
        <FormError message={serverError} />
        <TextField
          label="Email"
          type="email"
          autoComplete="email"
          inputMode="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          error={errors.email}
          placeholder="ban@email.com"
        />
        <PasswordField
          label="Mật khẩu"
          autoComplete="current-password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          error={errors.password}
        />
        <Button type="submit" size="lg" className="w-full" disabled={login.isPending}>
          {login.isPending && <Loader2 className="animate-spin" />}
          {login.isPending ? "Đang đăng nhập…" : "Đăng nhập"}
          {!login.isPending && <ArrowRight data-icon="inline-end" />}
        </Button>
      </form>

      <p className="text-center text-sm text-muted-foreground">
        Chưa có tài khoản?{" "}
        <Link href="/register" className="font-semibold text-primary hover:underline">Đăng ký miễn phí</Link>
      </p>
    </div>
  );
}
