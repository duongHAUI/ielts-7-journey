"use client";

import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { BookOpen, Headphones, Languages, Loader2, PenLine, Puzzle, SkipForward, Timer } from "lucide-react";
import { Button } from "@/components/ui/button";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { TestRunner } from "@/components/tests/test-runner";
import { errorMessage } from "@/lib/api/client";
import { onboardingApi, testsApi, type Attempt, type OnboardingState } from "@/lib/api/learning";
import { toast } from "sonner";
import { Header } from "./profile-step";

const PARTS = [
  { icon: Languages, title: "Từ vựng", text: "10 câu" },
  { icon: Puzzle, title: "Ngữ pháp", text: "11 câu" },
  { icon: BookOpen, title: "Đọc hiểu", text: "1 đoạn văn, 5 câu" },
  { icon: Headphones, title: "Nghe hiểu", text: "1 hội thoại, 5 câu" },
  { icon: PenLine, title: "Viết", text: "Không bắt buộc" },
];

export function PlacementStep({ state, onDone }: { state: OnboardingState; onDone: () => void }) {
  const [attempt, setAttempt] = useState<Attempt | null>(null);
  const resuming = !!state.placementAttemptId && !state.placementSubmitted;

  const start = useMutation({
    mutationFn: onboardingApi.startPlacement,
    onSuccess: setAttempt,
    onError: (e) => toast.error(errorMessage(e)),
  });
  const skip = useMutation({
    mutationFn: onboardingApi.skipPlacement,
    onSuccess: onDone,
    onError: (e) => toast.error(errorMessage(e)),
  });

  if (attempt) return <PlacementRunner attempt={attempt} onDone={onDone} />;

  return (
    <div className="space-y-8">
      <Header
        title="Bài kiểm tra đầu vào"
        desc="Khoảng 15–20 phút, không giới hạn thời gian. Câu nào không biết, bạn cứ bỏ qua – kết quả trung thực giúp lộ trình chính xác hơn."
      />
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        {PARTS.map(({ icon: Icon, title, text }) => (
          <div key={title} className="rounded-2xl border border-border/70 bg-card p-4 shadow-card">
            <Icon className="mb-3 size-6 text-primary" />
            <p className="font-semibold">{title}</p>
            <p className="text-sm text-muted-foreground">{text}</p>
          </div>
        ))}
      </div>
      <div className="flex items-start gap-3 rounded-2xl bg-primary-soft p-4 text-sm">
        <Timer className="mt-0.5 size-5 shrink-0 text-primary" />
        <p>
          Câu trả lời được <b>tự động lưu</b>. Nếu bạn đóng trang, lần sau có thể làm tiếp. Speaking chưa có trong bài kiểm tra này –
          trình độ nói sẽ được đánh giá khi bạn luyện với AI Speaking Partner.
        </p>
      </div>
      <div className="flex flex-col-reverse gap-3 border-t border-border pt-6 sm:flex-row sm:justify-between">
        <Button variant="ghost" size="lg" onClick={() => skip.mutate()} disabled={skip.isPending || start.isPending}>
          {skip.isPending ? <Loader2 className="animate-spin" /> : <SkipForward />} Bỏ qua, dùng trình độ tôi tự chọn
        </Button>
        <Button size="lg" onClick={() => start.mutate()} disabled={start.isPending || skip.isPending}>
          {start.isPending && <Loader2 className="animate-spin" />} {resuming ? "Làm tiếp bài kiểm tra" : "Bắt đầu làm bài"}
        </Button>
      </div>
    </div>
  );
}

function PlacementRunner({ attempt, onDone }: { attempt: Attempt; onDone: () => void }) {
  const test = useQuery({ queryKey: ["test", attempt.testId], queryFn: () => testsApi.get(attempt.testId), staleTime: Infinity });
  if (test.isPending) return <PageSkeleton />;
  if (test.isError) return <ErrorState error={test.error} onRetry={() => test.refetch()} />;
  return <TestRunner test={test.data} attempt={attempt} onSubmitted={() => onDone()} maxListeningPlays={2} />;
}
