"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { BookmarkPlus, Check, Highlighter, Loader2, Search, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Markdown } from "@/components/shared/markdown";
import { AddWordDialog, SpeakButton, useWordActions } from "@/components/vocabulary/word-ui";
import { vocabApi, type Word } from "@/lib/api/vocabulary";
import { cn } from "@/lib/utils";

type HighlightRegistry = { set: (n: string, h: unknown) => void; delete: (n: string) => void };
declare const Highlight: { new (...ranges: Range[]): unknown };

function highlightsApi(): HighlightRegistry | null {
  if (typeof CSS === "undefined" || !("highlights" in CSS) || typeof Highlight === "undefined") return null;
  return (CSS as unknown as { highlights: HighlightRegistry }).highlights;
}

/** Ranges for every occurrence of `needle` inside `root`'s text (works across inline elements). */
export function findRanges(root: HTMLElement, needle: string): Range[] {
  const nodes: { node: Text; start: number }[] = [];
  let full = "";
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const n = walker.currentNode as Text;
    nodes.push({ node: n, start: full.length });
    full += n.data;
  }
  const norm = (s: string) => s.replace(/[“”]/g, '"').replace(/[‘’]/g, "'");
  const hay = norm(full).toLowerCase();
  const ndl = norm(needle).toLowerCase().trim();
  const out: Range[] = [];
  if (!ndl) return out;
  let idx = hay.indexOf(ndl);
  const locate = (pos: number) => {
    let i = nodes.length - 1;
    while (i > 0 && nodes[i].start > pos) i--;
    return { node: nodes[i].node, offset: pos - nodes[i].start };
  };
  while (idx !== -1 && nodes.length) {
    const a = locate(idx);
    const b = locate(idx + ndl.length);
    const r = document.createRange();
    r.setStart(a.node, Math.min(a.offset, a.node.length));
    r.setEnd(b.node, Math.min(b.offset, b.node.length));
    out.push(r);
    idx = hay.indexOf(ndl, idx + ndl.length);
  }
  return out;
}

/**
 * Passage / transcript renderer with learner tools:
 * highlight text (persisted per attempt), look up a selected word and save it to the notebook,
 * and show answer evidence after submission.
 */
export function PassagePanel({
  markdown, storageKey, evidence, tools = true, className, plain,
}: {
  markdown: string; storageKey?: string; evidence?: string | null; tools?: boolean; className?: string; plain?: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const [marks, setMarks] = useState<string[]>(() => {
    if (!storageKey || typeof window === "undefined") return [];
    try { return JSON.parse(localStorage.getItem(storageKey) ?? "[]"); } catch { return []; }
  });
  const [sel, setSel] = useState<{ text: string; x: number; y: number } | null>(null);
  const [lookup, setLookup] = useState<{ text: string; state: "loading" | "found" | "missing"; word?: Word } | null>(null);
  const supported = highlightsApi() !== null;

  const paint = useCallback(() => {
    const api = highlightsApi();
    const root = ref.current;
    if (!api || !root) return;
    const user = marks.flatMap((m) => findRanges(root, m));
    api.set("user-hl", new Highlight(...user));
    if (evidence) {
      const ev = findRanges(root, evidence);
      api.set("evidence", new Highlight(...ev));
      ev[0]?.startContainer.parentElement?.scrollIntoView({ behavior: "smooth", block: "center" });
    } else api.delete("evidence");
  }, [marks, evidence]);

  useEffect(() => {
    paint();
    return () => { highlightsApi()?.delete("user-hl"); highlightsApi()?.delete("evidence"); };
  }, [paint, markdown, storageKey]);

  useEffect(() => {
    if (storageKey) try { localStorage.setItem(storageKey, JSON.stringify(marks)); } catch { /* */ }
  }, [marks, storageKey]);

  function onSelect() {
    if (!tools) return;
    const s = window.getSelection();
    const text = s?.toString().trim() ?? "";
    if (!s || !text || text.length > 300 || !ref.current?.contains(s.anchorNode)) { setSel(null); return; }
    const rect = s.getRangeAt(0).getBoundingClientRect();
    setSel({ text, x: rect.left + rect.width / 2, y: rect.top });
    setLookup(null);
  }

  async function doLookup(text: string) {
    setLookup({ text, state: "loading" });
    try {
      const w = await vocabApi.lookup(text);
      setLookup(w ? { text, state: "found", word: w } : { text, state: "missing" });
    } catch { setLookup({ text, state: "missing" }); }
  }

  const single = sel ? /^[A-Za-z'-]+$/.test(sel.text) : false;
  const already = sel ? marks.some((m) => m.toLowerCase() === sel.text.toLowerCase()) : false;

  return (
    <div className={cn("relative", className)}>
      <div ref={ref} onMouseUp={onSelect} onTouchEnd={() => setTimeout(onSelect, 50)} onKeyUp={onSelect}>
        {plain ? <div className="text-[15px] leading-relaxed whitespace-pre-line">{markdown}</div> : <Markdown>{markdown}</Markdown>}
      </div>
      {tools && (
        <div className="mt-3 flex flex-wrap items-center gap-2 border-t border-border/60 pt-3 text-xs text-muted-foreground">
          <Highlighter className="size-3.5" />
          {supported ? "Bôi đen chữ để tô sáng hoặc tra từ." : "Bôi đen chữ để tra từ. (Trình duyệt chưa hỗ trợ tô sáng.)"}
          {marks.length > 0 && <button className="text-primary hover:underline" onClick={() => setMarks([])}>Xóa {marks.length} đoạn tô sáng</button>}
        </div>
      )}

      {sel && (
        <div className="fixed z-50 -translate-x-1/2 -translate-y-full pb-2" style={{ left: Math.min(Math.max(sel.x, 140), window.innerWidth - 140), top: Math.max(sel.y, 60) }} role="dialog" aria-label="Công cụ văn bản">
          <div className="w-64 rounded-xl border border-border bg-popover p-2 shadow-raised">
            {!lookup ? (
              <div className="flex gap-1">
                {supported && (
                  <Button size="sm" variant="ghost" className="flex-1" onClick={() => { setMarks((m) => already ? m.filter((x) => x.toLowerCase() !== sel.text.toLowerCase()) : [...m, sel.text]); setSel(null); window.getSelection()?.removeAllRanges(); }}>
                    <Highlighter /> {already ? "Bỏ tô" : "Tô sáng"}
                  </Button>
                )}
                {single && <Button size="sm" variant="ghost" className="flex-1" onClick={() => doLookup(sel.text)}><Search /> Tra từ</Button>}
                <Button size="icon-sm" variant="ghost" onClick={() => setSel(null)} aria-label="Đóng"><X /></Button>
              </div>
            ) : (
              <LookupCard lookup={lookup} onClose={() => { setSel(null); setLookup(null); }} />
            )}
          </div>
        </div>
      )}
    </div>
  );
}

function LookupCard({ lookup, onClose }: { lookup: { text: string; state: "loading" | "found" | "missing"; word?: Word }; onClose: () => void }) {
  const { learn } = useWordActions();
  const [saved, setSaved] = useState(false);
  if (lookup.state === "loading") return <p className="flex items-center gap-2 p-2 text-sm"><Loader2 className="size-4 animate-spin" /> Đang tra “{lookup.text}”…</p>;
  if (lookup.state === "missing" || !lookup.word)
    return (
      <div className="space-y-2 p-1 text-sm">
        <p>“{lookup.text}” chưa có trong kho từ.</p>
        <AddWordDialog initialWord={lookup.text} trigger={(open) => <Button size="sm" className="w-full" onClick={open}><BookmarkPlus /> Thêm vào sổ tay</Button>} />
        <Button size="sm" variant="ghost" className="w-full" onClick={onClose}>Đóng</Button>
      </div>
    );
  const w = lookup.word;
  const inBook = saved || !!w.state?.firstLearnedAt;
  return (
    <div className="space-y-1.5 p-1 text-sm">
      <div className="flex items-center justify-between">
        <p className="font-semibold">{w.word} <span className="font-normal text-muted-foreground">{w.phonetic}</span></p>
        <SpeakButton text={w.word} />
      </div>
      <p className="text-vocabulary">{w.meaningVi}</p>
      {w.meaningEn && <p className="text-xs text-muted-foreground">{w.meaningEn}</p>}
      <div className="flex gap-1 pt-1">
        <Button size="sm" className="flex-1" disabled={inBook || learn.isPending} onClick={() => learn.mutate(w.id, { onSuccess: () => setSaved(true) })}>
          {inBook ? <Check /> : <BookmarkPlus />} {inBook ? "Đã lưu" : "Lưu từ"}
        </Button>
        <Button size="sm" variant="ghost" onClick={onClose}>Đóng</Button>
      </div>
    </div>
  );
}
