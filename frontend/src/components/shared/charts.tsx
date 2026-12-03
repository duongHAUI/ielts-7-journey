"use client";

import { Bar, BarChart, CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";

/**
 * Validated categorical palette (scripts/validate_palette.js, light mode: all checks pass for the 2-slot set).
 * Order is fixed — never cycled. Slots 3–4 need visible labels/table (contrast WARN), which the charts provide.
 */
export const SERIES = ["#6a42e0", "#e0699f", "#2f9d8a", "#e08a2e"] as const;

export interface SeriesDef { key: string; label: string }

function fmtDate(d: string) {
  const [, m, day] = d.split("-");
  return `${Number(day)}/${Number(m)}`;
}

function Legend({ series }: { series: SeriesDef[] }) {
  if (series.length < 2) return null;
  return (
    <ul className="mb-2 flex flex-wrap gap-4 text-xs text-muted-foreground">
      {series.map((s, i) => (
        <li key={s.key} className="flex items-center gap-1.5"><span className="size-2.5 rounded-sm" style={{ background: SERIES[i] }} />{s.label}</li>
      ))}
    </ul>
  );
}

function TooltipBox({ active, payload, label, series, unit }: { active?: boolean; payload?: { dataKey: string; value: number }[]; label?: string; series: SeriesDef[]; unit?: string }) {
  if (!active || !payload?.length) return null;
  return (
    <div className="rounded-xl border border-border bg-popover px-3 py-2 text-xs shadow-raised">
      <p className="mb-1 font-semibold">{label && /^\d{4}-/.test(label) ? fmtDate(label) : label}</p>
      {payload.map((p) => {
        const i = series.findIndex((s) => s.key === p.dataKey);
        return (
          <p key={p.dataKey} className="flex items-center gap-1.5 text-muted-foreground">
            <span className="size-2 rounded-sm" style={{ background: SERIES[i] }} />
            {series[i]?.label}: <b className="text-foreground tabular">{p.value}{unit}</b>
          </p>
        );
      })}
    </div>
  );
}

/** Grouped bars over time (thin bars, rounded data-ends, 2px gap, hover tooltip, legend for ≥2 series). */
export function TimeBars<T extends { date?: string }>({ data, series, xKey = "date", height = 200, unit, label }: {
  data: T[]; series: SeriesDef[]; xKey?: string; height?: number; unit?: string; label: string;
}) {
  return (
    <figure aria-label={label}>
      <Legend series={series} />
      <div style={{ height }}>
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} barGap={2} barCategoryGap="24%" margin={{ top: 4, right: 4, bottom: 0, left: -24 }}>
            <CartesianGrid vertical={false} stroke="var(--border)" strokeDasharray="0" />
            <XAxis dataKey={xKey} tickFormatter={(v: string) => (/^\d{4}-/.test(v) ? fmtDate(v) : v)} tickLine={false} axisLine={false} fontSize={11} stroke="var(--muted-foreground)" interval="preserveStartEnd" minTickGap={16} />
            <YAxis allowDecimals={false} tickLine={false} axisLine={false} fontSize={11} stroke="var(--muted-foreground)" />
            <Tooltip cursor={{ fill: "var(--muted)", opacity: 0.6 }} content={<TooltipBox series={series} unit={unit} />} />
            {series.map((s, i) => <Bar key={s.key} dataKey={s.key} fill={SERIES[i]} radius={[4, 4, 0, 0]} maxBarSize={18} />)}
          </BarChart>
        </ResponsiveContainer>
      </div>
      <TableView data={data} series={series} xKey={xKey} />
    </figure>
  );
}

/** Line trend (2px lines, ≥8px markers, crosshair tooltip). Use a fixed domain for bands (0–9). */
export function TrendLine<T>({ data, series, xKey, height = 200, domain, label, unit }: {
  data: T[]; series: SeriesDef[]; xKey: string; height?: number; domain?: [number, number]; label: string; unit?: string;
}) {
  return (
    <figure aria-label={label}>
      <Legend series={series} />
      <div style={{ height }}>
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: -24 }}>
            <CartesianGrid vertical={false} stroke="var(--border)" />
            <XAxis dataKey={xKey} tickFormatter={(v: string) => (/^\d{4}-/.test(String(v)) ? fmtDate(String(v).slice(0, 10)) : v)} tickLine={false} axisLine={false} fontSize={11} stroke="var(--muted-foreground)" minTickGap={16} />
            <YAxis domain={domain ?? ["auto", "auto"]} tickLine={false} axisLine={false} fontSize={11} stroke="var(--muted-foreground)" />
            <Tooltip cursor={{ stroke: "var(--muted-foreground)", strokeDasharray: "3 3" }} content={<TooltipBox series={series} unit={unit} />} />
            {series.map((s, i) => (
              <Line key={s.key} dataKey={s.key} stroke={SERIES[i]} strokeWidth={2} dot={{ r: 4, strokeWidth: 2, stroke: "var(--card)", fill: SERIES[i] }} activeDot={{ r: 5 }} connectNulls type="monotone" />
            ))}
          </LineChart>
        </ResponsiveContainer>
      </div>
      <TableView data={data} series={series} xKey={xKey} />
    </figure>
  );
}

/** Accessible table alternative for every chart. */
function TableView<T>({ data, series, xKey }: { data: T[]; series: SeriesDef[]; xKey: string }) {
  return (
    <details className="mt-2 text-xs text-muted-foreground">
      <summary className="cursor-pointer select-none hover:text-foreground">Xem dạng bảng</summary>
      <div className="mt-2 max-h-48 overflow-auto rounded-lg border border-border">
        <table className="w-full text-left tabular">
          <thead className="bg-muted"><tr><th className="px-2 py-1">{xKey === "date" ? "Ngày" : ""}</th>{series.map((s) => <th key={s.key} className="px-2 py-1">{s.label}</th>)}</tr></thead>
          <tbody>
            {data.map((row, i) => {
              const r = row as Record<string, unknown>;
              return (
                <tr key={i} className="border-t border-border/60">
                  <td className="px-2 py-1">{String(r[xKey] ?? "")}</td>
                  {series.map((s) => <td key={s.key} className="px-2 py-1">{r[s.key] === null || r[s.key] === undefined ? "—" : String(r[s.key])}</td>)}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </details>
  );
}
