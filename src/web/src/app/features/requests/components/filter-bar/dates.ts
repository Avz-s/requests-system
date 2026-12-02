/** The picked calendar day as YYYY-MM-DD; the API reads it as that day in UTC (Q11a). */
export function toIsoDate(date: Date | null | undefined): string | undefined {
  if (!date) {
    return undefined;
  }

  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export function fromIsoDate(value: string | undefined): Date | null {
  if (!value) {
    return null;
  }

  const [year, month, day] = value.split('-').map(Number);
  return new Date(year, month - 1, day);
}

export function addDays(date: Date | null | undefined, days: number): Date | null {
  return date ? new Date(date.getFullYear(), date.getMonth(), date.getDate() + days) : null;
}
