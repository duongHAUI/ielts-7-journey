"use client";

import Link from "next/link";
import { Construction } from "lucide-react";
import { buttonVariants } from "@/components/ui/button";
import { EmptyState } from "@/components/shared/feedback";
import { PageHeader } from "@/components/shared/page";

/** Shown for areas that are scheduled in a later build phase (honest, no fake data). */
export function ComingSoon({ title, description, phase }: { title: string; description: string; phase: string }) {
  return (
    <div>
      <PageHeader title={title} description={description} />
      <EmptyState
        icon={Construction}
        title={`Đang được xây dựng (${phase})`}
        description="Khu vực này sẽ có trong giai đoạn phát triển tiếp theo. Trong lúc chờ, hãy tiếp tục lộ trình học của bạn."
        action={<Link href="/roadmap" className={buttonVariants({ variant: "outline" })}>Về lộ trình</Link>}
      />
    </div>
  );
}
