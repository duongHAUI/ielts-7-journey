"use client";

import Link from "next/link";
import { useState } from "react";
import { useRouter } from "next/navigation";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Loader2, Sparkles } from "lucide-react";
import { Button } from "@/components/ui/button";
import { FormError, PasswordField, TextField } from "@/components/shared/form";
import { ApiError, api } from "@/lib/api/client";
import type { SessionUser } from "@/lib/api/types";
import { sessionKey } from "@/hooks/use-session";

export default function RegisterPage() {
  const router = useRouter();
  const qc = useQueryClient();
  const [form, setForm] = useState({ displayName: "", email: "", password: "" });
  const [errors, setErrors] = useState<Record<string, string>>({});

  const register = useMutation({
    mutationFn: () => api.post<SessionUser>("/auth/register", form),
    onSuccess: (user) => {
      qc.setQueryData(sessionKey, user);
      router.replace("/onboarding");
      router.refresh();
    },
    onError: (e) => {
      if (e instanceof ApiError) {
        const fe: Record<string, string> = {};
        for (const [k, v] of Object.entries(e.fieldErrors)) fe[k] = v[0];
        setErrors(fe);
      }
    },
  });

  function validate() {
    const errs: Record<string, string> = {};
    if (!form.displayName.trim()) errs.displayName = "Vui lòng nhập tên của bạn.";
    if (!/^\S+@\S+\.\S+$/.test(form.email.trim())) errs.email = "Vui lòng nhập email hợp lệ.";
    if (form.password.length < 8) errs.password = "Mật khẩu cần ít nhất 8 ký tự.";
    else if (!/\d/.test(form.password) || !/[a-z]/.test(form.password)) errs.password = "Mật khẩu cần có cả chữ thường và chữ số.";
    return errs;
  }

  function submit(e: React.FormEvent) {
    e.preventDefault();
    const errs = validate();
    setErrors(errs);
    if (Object.keys(errs).length === 0) register.mutate();
  }

  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm((f) => ({ ...f, [k]: e.target.value }));
  const generalError =
    register.error instanceof ApiError && Object.keys(register.error.fieldErrors).length === 0 ? register.error.message : null;

  return (
    <div className="space-y-7">
      <div className="space-y-2">
        <h1 className="text-[1.75rem] font-bold">Tạo tài khoản</h1>
        <p className="text-muted-foreground">Chỉ mất 1 phút. Sau đó mình sẽ cùng bạn xác định trình độ và lập lộ trình.</p>
      </div>

      <form onSubmit={submit} className="space-y-4" noValidate>
        <FormError message={generalError} />
        <TextField label="Tên của bạn" autoComplete="given-name" value={form.displayName} onChange={set("displayName")} error={errors.displayName} placeholder="Ví dụ: Minh Anh" maxLength={80} />
        <TextField label="Email" type="email" inputMode="email" autoComplete="email" value={form.email} onChange={set("email")} error={errors.email} placeholder="ban@email.com" />
        <PasswordField
          label="Mật khẩu"
          autoComplete="new-password"
          value={form.password}
          onChange={set("password")}
          error={errors.password}
          hint="Ít nhất 8 ký tự, gồm chữ thường và chữ số."
        />
        <Button type="submit" size="lg" className="w-full" disabled={register.isPending}>
          {register.isPending ? <Loader2 className="animate-spin" /> : <Sparkles data-icon="inline-start" />}
          {register.isPending ? "Đang tạo tài khoản…" : "Bắt đầu hành trình"}
        </Button>
      </form>

      <p className="text-center text-sm text-muted-foreground">
        Đã có tài khoản?{" "}
        <Link href="/login" className="font-semibold text-primary hover:underline">Đăng nhập</Link>
      </p>
    </div>
  );
}
