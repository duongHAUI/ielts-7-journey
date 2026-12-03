import { BarChart3, Cpu, Map, Smartphone } from "lucide-react";
import { Logo } from "@/components/layout/logo";

const FEATURES = [
  { icon: Map, title: "Lộ trình cá nhân hóa", text: "Từ mất gốc đến IELTS 7.0, điều chỉnh theo kết quả thật của bạn." },
  { icon: Cpu, title: "AI chấm & sửa chi tiết", text: "Writing và Speaking được nhận xét từng câu, giải thích bằng tiếng Việt." },
  { icon: BarChart3, title: "Theo dõi tiến độ", text: "Biết rõ điểm mạnh, điểm yếu và việc cần làm mỗi ngày." },
  { icon: Smartphone, title: "Học mọi lúc", text: "Trải nghiệm tối ưu trên cả máy tính và điện thoại." },
];

export default function AuthLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="grid min-h-dvh lg:grid-cols-[1.05fr_1fr]">
      <aside className="relative hidden overflow-hidden bg-sidebar p-10 text-white lg:flex lg:flex-col">
        <div className="pointer-events-none absolute -top-32 -right-24 size-[420px] rounded-full bg-[oklch(0.56_0.21_285/0.35)] blur-3xl" />
        <div className="pointer-events-none absolute -bottom-40 -left-24 size-[380px] rounded-full bg-[oklch(0.6_0.17_255/0.25)] blur-3xl" />
        <Logo />
        <div className="relative mt-auto mb-auto max-w-lg space-y-8 pt-12">
          <div className="space-y-3">
            <h1 className="text-4xl leading-tight font-bold text-white">
              Hành trình đến <span className="text-[oklch(0.85_0.13_85)]">IELTS 7.0</span> bắt đầu từ hôm nay.
            </h1>
            <p className="text-lg text-sidebar-foreground">
              Mỗi ngày bạn biết chính xác cần học gì, vì sao, và bước tiếp theo là gì.
            </p>
          </div>
          <ul className="grid gap-4">
            {FEATURES.map(({ icon: Icon, title, text }) => (
              <li key={title} className="flex gap-4 rounded-2xl bg-white/5 p-4 ring-1 ring-white/10">
                <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-white/10">
                  <Icon className="size-5" />
                </div>
                <div>
                  <p className="font-semibold text-white">{title}</p>
                  <p className="text-sm text-sidebar-foreground">{text}</p>
                </div>
              </li>
            ))}
          </ul>
        </div>
      </aside>
      <main className="flex flex-col px-5 py-8 sm:px-10">
        <div className="lg:hidden"><Logo tone="dark" /></div>
        <div className="mx-auto flex w-full max-w-md flex-1 flex-col justify-center py-10">{children}</div>
      </main>
    </div>
  );
}
