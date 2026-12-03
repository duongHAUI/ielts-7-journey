import { GraduationCap } from "lucide-react";
import { cn } from "@/lib/utils";

export function Logo({ compact = false, className, tone = "light" }: { compact?: boolean; className?: string; tone?: "light" | "dark" }) {
  return (
    <div className={cn("flex items-center gap-2.5", className)}>
      <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-gradient-to-br from-[oklch(0.62_0.2_285)] to-[oklch(0.5_0.2_265)] text-white shadow-sm">
        <GraduationCap className="size-6" />
      </div>
      {!compact && (
        <div className={cn("leading-tight", tone === "light" ? "text-white" : "text-foreground")}>
          <div className="text-[15px] font-bold tracking-tight">IELTS 7.0</div>
          <div className={cn("text-xs", tone === "light" ? "text-sidebar-foreground/80" : "text-muted-foreground")}>Journey</div>
        </div>
      )}
    </div>
  );
}
