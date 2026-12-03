"use client";

import { useEffect, useRef, useState } from "react";
import { Gauge, Pause, Play, RotateCcw, Volume2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

const SPEEDS = [0.75, 0.9, 1, 1.25];

function fmt(sec: number) {
  if (!Number.isFinite(sec)) return "0:00";
  const s = Math.max(0, Math.floor(sec));
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
}

/**
 * Audio workspace player.
 * - practice: pause, seek, speed, unlimited replays (unless maxPlays)
 * - exam: plays once, no pause/seek/speed (IELTS rules)
 * Uses the recorded file when available; otherwise reads the script line-by-line with the
 * browser's speech synthesis and says so clearly (never pretends it is a recording).
 */
export function SpeechPlayer({
  audioUrl, script, maxPlays, title, className, mode = "practice",
}: {
  audioUrl?: string | null; script?: string | null; maxPlays?: number; title?: string; className?: string; mode?: "practice" | "exam";
}) {
  const exam = mode === "exam";
  const limit = exam ? 1 : maxPlays;
  const [supported] = useState(() => typeof window === "undefined" || !!audioUrl || "speechSynthesis" in window);
  const [playing, setPlaying] = useState(false);
  const [plays, setPlays] = useState(0);
  const [speed, setSpeed] = useState(1);
  const [time, setTime] = useState(0);
  const [duration, setDuration] = useState(0);
  const [line, setLine] = useState(0);
  const audioRef = useRef<HTMLAudioElement | null>(null);
  const lineRef = useRef(0);
  const speedRef = useRef(1);
  const stopped = useRef(true);

  const lines = (script ?? "").split(/\n+/).map((l) => l.trim()).filter(Boolean);
  const exhausted = limit !== undefined && plays >= limit && !playing;

  useEffect(() => () => { stopped.current = true; if (typeof window !== "undefined" && "speechSynthesis" in window) window.speechSynthesis.cancel(); }, []);

  function speakFrom(i: number) {
    const synth = window.speechSynthesis;
    if (stopped.current) return;
    if (i >= lines.length) { setPlaying(false); stopped.current = true; lineRef.current = 0; setLine(lines.length); return; }
    lineRef.current = i;
    setLine(i);
    const raw = lines[i];
    const m = raw.match(/^([A-Z][\w ]{0,20}):\s*(.*)$/);
    const speaker = m?.[1];
    const text = (m?.[2] ?? raw).trim();
    const voices = synth.getVoices().filter((v) => v.lang.startsWith("en"));
    const primary = voices.find((v) => /en-GB/i.test(v.lang)) ?? voices[0];
    const alt = voices.find((v) => v !== primary) ?? primary;
    const u = new SpeechSynthesisUtterance(text);
    u.lang = "en-GB";
    u.rate = 0.92 * speedRef.current;
    // Alternate voices per speaker so dialogues are easier to follow.
    const speakers = [...new Set(lines.map((l) => l.match(/^([A-Z][\w ]{0,20}):/)?.[1]).filter(Boolean))];
    const v = speaker && speakers.indexOf(speaker) % 2 === 1 ? alt : primary;
    if (v) u.voice = v;
    u.onend = () => setTimeout(() => speakFrom(i + 1), 250);
    u.onerror = () => { if (!stopped.current) speakFrom(i + 1); };
    synth.speak(u);
  }

  function start(fromStart: boolean) {
    if (exhausted) return;
    if (fromStart || line >= lines.length) { setPlays((p) => p + 1); lineRef.current = 0; }
    setPlaying(true);
    if (audioUrl && audioRef.current) {
      if (fromStart) audioRef.current.currentTime = 0;
      audioRef.current.playbackRate = speedRef.current;
      audioRef.current.play().catch(() => setPlaying(false));
      return;
    }
    stopped.current = false;
    window.speechSynthesis.cancel();
    speakFrom(fromStart ? 0 : lineRef.current);
  }

  function pause() {
    setPlaying(false);
    if (audioRef.current) audioRef.current.pause();
    else { stopped.current = true; window.speechSynthesis.cancel(); } // resumes from the current line
  }

  function changeSpeed(s: number) {
    speedRef.current = s;
    setSpeed(s);
    if (audioRef.current) audioRef.current.playbackRate = s;
  }

  const started = plays > 0;
  const progress = audioUrl ? (duration ? time / duration : 0) : lines.length ? Math.min(1, line / lines.length) : 0;
  const finished = !playing && started && (audioUrl ? time >= duration - 0.2 : line >= lines.length);
  const mainLabel = playing ? "Tạm dừng" : !started ? "Phát" : finished ? "Nghe lại" : "Tiếp tục";

  return (
    <div className={cn("rounded-2xl border border-listening/20 bg-listening/5 p-4", className)}>
      <div className="flex items-center gap-3">
        <Button
          type="button" size="icon-lg" className="shrink-0 rounded-full bg-listening text-white hover:bg-listening/90"
          onClick={() => (playing ? pause() : start(!started || finished))}
          disabled={!supported || exhausted || (exam && playing)}
          aria-label={mainLabel}
        >
          {playing ? <Pause /> : finished ? <RotateCcw /> : <Play />}
        </Button>
        <div className="min-w-0 flex-1">
          <div className="flex items-center justify-between gap-2">
            <p className="truncate text-sm font-semibold">{title ?? "Bài nghe"}</p>
            <span className="shrink-0 text-xs text-muted-foreground tabular">
              {audioUrl ? `${fmt(time)} / ${fmt(duration)}` : lines.length ? `Câu ${Math.min(line + (playing ? 1 : 0), lines.length)}/${lines.length}` : ""}
            </span>
          </div>
          <input
            type="range" min={0} max={1000} value={Math.round(progress * 1000)} aria-label="Tiến độ âm thanh"
            disabled={exam || !started}
            onChange={(e) => {
              const p = Number(e.target.value) / 1000;
              if (audioUrl && audioRef.current && duration) { audioRef.current.currentTime = p * duration; setTime(p * duration); }
              else if (lines.length) {
                const i = Math.min(lines.length - 1, Math.floor(p * lines.length));
                lineRef.current = i; setLine(i);
                if (playing) { stopped.current = true; window.speechSynthesis.cancel(); stopped.current = false; speakFrom(i); }
              }
            }}
            className="mt-1.5 h-1.5 w-full cursor-pointer accent-[var(--skill-listening)] disabled:cursor-default"
          />
          <p className="mt-1 text-xs text-muted-foreground">
            {exam
              ? (started ? (playing ? "Đang phát – chế độ thi chỉ nghe một lần" : "Đã phát xong") : "Chế độ thi: chỉ được nghe một lần, không tạm dừng")
              : exhausted ? "Bạn đã dùng hết lượt nghe" : limit ? `Đã nghe ${plays}/${limit} lần` : started ? `Đã nghe ${plays} lần` : "Bấm để nghe"}
          </p>
        </div>
        {!exam && (
          <label className="hidden shrink-0 items-center gap-1 text-xs text-muted-foreground sm:flex" title="Tốc độ phát">
            <Gauge className="size-4" />
            <select value={speed} onChange={(e) => changeSpeed(Number(e.target.value))} className="rounded-md border border-border bg-card px-1 py-1 text-xs" aria-label="Tốc độ phát">
              {SPEEDS.map((s) => <option key={s} value={s}>{s}×</option>)}
            </select>
          </label>
        )}
      </div>
      {!exam && (
        <div className="mt-2 flex gap-1 sm:hidden" role="group" aria-label="Tốc độ phát">
          {SPEEDS.map((s) => (
            <button key={s} type="button" onClick={() => changeSpeed(s)} className={cn("h-8 flex-1 rounded-lg border text-xs", speed === s ? "border-listening bg-listening/10 font-semibold" : "border-border")}>{s}×</button>
          ))}
        </div>
      )}
      {audioUrl ? (
        <audio ref={audioRef} src={audioUrl} preload="metadata"
          onTimeUpdate={(e) => setTime(e.currentTarget.currentTime)} onLoadedMetadata={(e) => setDuration(e.currentTarget.duration)}
          onEnded={() => setPlaying(false)} />
      ) : (
        <p className="mt-2 flex items-center gap-1.5 text-xs text-muted-foreground">
          <Volume2 className="size-3.5 shrink-0" />
          {supported ? "Âm thanh được đọc bằng giọng máy của trình duyệt (nội dung mẫu chưa có file ghi âm thật)." : "Trình duyệt không hỗ trợ đọc văn bản. Hãy dùng Chrome, Edge hoặc Safari bản mới."}
        </p>
      )}
    </div>
  );
}
