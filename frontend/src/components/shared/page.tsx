import { cn } from "@/lib/utils";

export function PageHeader({
  title,
  description,
  actions,
  className,
}: {
  title: React.ReactNode;
  description?: React.ReactNode;
  actions?: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={cn("mb-6 flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between", className)}>
      <div className="min-w-0 space-y-1">
        <h1 className="text-2xl font-bold sm:text-[1.7rem]">{title}</h1>
        {description && <p className="text-sm text-muted-foreground sm:text-base">{description}</p>}
      </div>
      {actions && <div className="flex shrink-0 flex-wrap gap-2">{actions}</div>}
    </div>
  );
}

export function SectionTitle({ children, action, className }: { children: React.ReactNode; action?: React.ReactNode; className?: string }) {
  return (
    <div className={cn("mb-3 flex items-center justify-between gap-2", className)}>
      <h2 className="text-lg font-semibold">{children}</h2>
      {action}
    </div>
  );
}

/** Small label that marks demo / seed / estimated data so it is never mistaken for real results. */
export function DataBadge({ kind }: { kind: "demo" | "seed" | "estimate" }) {
  const map = {
    demo: { text: "Demo – chưa cấu hình AI", cls: "bg-warning/15 text-[oklch(0.45_0.1_70)] border-warning/30" },
    seed: { text: "Nội dung mẫu", cls: "bg-info/10 text-info border-info/20" },
    estimate: { text: "Ước tính", cls: "bg-primary-soft text-primary border-primary/20" },
  }[kind];
  return <span className={cn("inline-flex items-center rounded-full border px-2 py-0.5 text-[11px] font-medium", map.cls)}>{map.text}</span>;
}
