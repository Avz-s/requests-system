import { Injectable, Injector, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

const STORAGE_KEY = 'requests.userName';
export const USER_NAME_MAX_LENGTH = 100;

/**
 * The name recorded as ChangedBy in the history (Q04, Q04a). Typed by the user and kept in this
 * browser. Not authentication: anyone can type any name.
 */
@Injectable({ providedIn: 'root' })
export class UserNameService {
  private readonly injector = inject(Injector);
  readonly name = signal<string | null>(readStored());

  set(name: string): void {
    const trimmed = name.trim().slice(0, USER_NAME_MAX_LENGTH);
    this.name.set(trimmed || null);
    try {
      if (trimmed) {
        localStorage.setItem(STORAGE_KEY, trimmed);
      } else {
        localStorage.removeItem(STORAGE_KEY);
      }
    } catch {
      // Storage can be blocked; the name still works until the page is closed.
    }
  }

  /** Opens the name dialog; resolves with the saved name, or null when cancelled. */
  async ask(): Promise<string | null> {
    // Loaded on first use, so the dialog code stays out of the first download.
    const [{ MatDialog }, { UserNameDialog }] = await Promise.all([
      import('@angular/material/dialog'),
      import('./user-name-dialog'),
    ]);
    const ref = this.injector.get(MatDialog).open<InstanceType<typeof UserNameDialog>, string | null, string>(UserNameDialog, {
      data: this.name(),
      width: '400px',
    });
    const name = await firstValueFrom(ref.afterClosed());
    if (name) {
      this.set(name);
    }

    return name ? this.name() : null;
  }

  /** The current name, asking for it first if there is none yet. */
  async require(): Promise<string | null> {
    return this.name() ?? this.ask();
  }
}

function readStored(): string | null {
  try {
    return localStorage.getItem(STORAGE_KEY) || null;
  } catch {
    return null;
  }
}
