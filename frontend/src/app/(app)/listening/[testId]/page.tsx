"use client";

import { useParams } from "next/navigation";
import { PracticeWorkspace } from "@/components/practice/practice-workspace";

export default function ListeningTestPage() {
  const { testId } = useParams<{ testId: string }>();
  return <PracticeWorkspace testId={testId} backHref="/listening" />;
}
