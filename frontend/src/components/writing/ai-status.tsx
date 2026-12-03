import { Info, Sparkles } from "lucide-react";

/** Tells the learner honestly whether real AI or the demo rule engine is active. */
export function AiStatusBanner({ aiConfigured, demoAllowed }: { aiConfigured: boolean; demoAllowed: boolean }) {
  if (aiConfigured)
    return (
      <p className="flex items-start gap-2 rounded-2xl border border-primary/20 bg-primary-soft/60 p-3 text-sm">
        <Sparkles className="mt-0.5 size-4 shrink-0 text-primary" />
        Bài viết được AI đánh giá theo 4 tiêu chí IELTS. Band là <b>ước tính để học tập</b>, không phải điểm thi chính thức.
      </p>
    );
  return (
    <p className="flex items-start gap-2 rounded-2xl border border-warning/40 bg-warning/10 p-3 text-sm">
      <Info className="mt-0.5 size-4 shrink-0 text-[oklch(0.55_0.13_70)]" />
      {demoAllowed
        ? <span>Chưa cấu hình AI provider – đang dùng <b>chế độ DEMO</b>: chỉ phát hiện một số lỗi cơ bản bằng quy tắc, điểm không phản ánh band thật. Quản trị viên cần thêm <code>ANTHROPIC_API_KEY</code> ở backend (xem docs/AI_SETUP.md).</span>
        : <span>Tính năng chấm bài bằng AI chưa được cấu hình. Bạn vẫn có thể viết và lưu bài; việc chấm sẽ khả dụng khi quản trị viên cấu hình AI.</span>}
    </p>
  );
}
