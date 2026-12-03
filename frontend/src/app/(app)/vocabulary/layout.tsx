import { PageHeader } from "@/components/shared/page";
import { VocabTabs } from "@/components/vocabulary/word-ui";

export default function VocabularyLayout({ children }: { children: React.ReactNode }) {
  return (
    <div>
      <PageHeader title="Từ vựng" description="Học từ theo trình độ và chủ đề IELTS, ghi nhớ lâu bằng phương pháp lặp lại ngắt quãng." />
      <VocabTabs />
      {children}
    </div>
  );
}
