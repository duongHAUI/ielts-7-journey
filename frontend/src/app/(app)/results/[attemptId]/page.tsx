"use client";

import { useParams } from "next/navigation";
import { useQuery } from "@tanstack/react-query";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { ResultView } from "@/components/tests/result-view";
import { testsApi } from "@/lib/api/learning";

export default function ResultPage() {
  const { attemptId } = useParams<{ attemptId: string }>();
  const q = useQuery({ queryKey: ["result", attemptId], queryFn: () => testsApi.result(attemptId), staleTime: Infinity });
  if (q.isPending) return <PageSkeleton />;
  if (q.isError) return <ErrorState error={q.error} onRetry={() => q.refetch()} />;
  const r = q.data;
  const base = r.category === "Listening" ? "/listening" : r.category === "Reading" ? "/reading" : "/tests";
  return <ResultView r={r} retryHref={`${base}/${r.testId}`} backHref={base} />;
}
