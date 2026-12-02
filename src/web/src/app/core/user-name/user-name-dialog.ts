import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

/** Asks for the name shown in the history. Closes with the typed name, or nothing when cancelled. */
@Component({
  selector: 'app-user-name-dialog',
  imports: [MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>Your name</h2>
    <form (submit)="$event.preventDefault(); save()">
      <mat-dialog-content>
        <p class="intro">Status changes are recorded in the history under this name. It is not a login.</p>
        <mat-form-field class="field">
          <mat-label>Name</mat-label>
          <input matInput dir="auto" cdkFocusInitial maxlength="100" autocomplete="name"
            [value]="name()" (input)="name.set($any($event.target).value)" />
        </mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Cancel</button>
        <button mat-flat-button type="submit" [disabled]="!valid()">Save</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .intro { margin: 0 0 12px; }
    .field { width: 100%; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UserNameDialog {
  private readonly ref = inject<MatDialogRef<UserNameDialog, string>>(MatDialogRef);
  protected readonly name = signal(inject<string | null>(MAT_DIALOG_DATA) ?? '');
  protected readonly valid = computed(() => this.name().trim().length > 0);

  protected save(): void {
    if (this.valid()) {
      this.ref.close(this.name().trim());
    }
  }
}
