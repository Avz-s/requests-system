import { Injectable } from '@angular/core';
import { MatPaginatorIntl } from '@angular/material/paginator';

const numbers = new Intl.NumberFormat('en-US');

/**
 * Paginator text with thousands separators (like the summary), and never a range past the
 * total: a page after the last result says so instead of "100001 – 100025 of 100000".
 */
@Injectable()
export class RangeLabelIntl extends MatPaginatorIntl {
  override itemsPerPageLabel = 'Rows per page:';

  override getRangeLabel = (page: number, pageSize: number, length: number): string => {
    const total = numbers.format(length);
    if (length === 0) {
      return `0 of ${total}`;
    }

    const first = page * pageSize + 1;
    if (first > length) {
      return `Page ${numbers.format(page + 1)} is past the end (${total})`;
    }

    return `${numbers.format(first)} – ${numbers.format(Math.min(first + pageSize - 1, length))} of ${total}`;
  };
}
