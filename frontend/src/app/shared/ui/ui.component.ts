import { CommonModule, DOCUMENT } from '@angular/common';
import { AfterViewInit, Component, ElementRef, EventEmitter, HostListener, Inject, Input, OnChanges, OnDestroy, Output, QueryList, SimpleChanges, ViewChildren } from '@angular/core';

export type UiVariant = 'primary' | 'secondary' | 'ghost' | 'danger';
export type UiSize = 'sm' | 'md' | 'lg';
export type StatusTone = 'neutral' | 'success' | 'warning' | 'error' | 'info';
export interface ToastMessage { id: string; text: string; tone: Exclude<StatusTone, 'neutral'>; }

@Component({ selector: 'app-ui', standalone: true, imports: [CommonModule], templateUrl: './ui.component.html', styleUrls: ['./ui.component.css'] })
export class UiComponent implements OnChanges, AfterViewInit, OnDestroy {
  @Input() kind: 'button' | 'card' | 'status' | 'empty' | 'skeleton' | 'modal' | 'toast-region' = 'card';
  @Input() variant: UiVariant = 'secondary';
  @Input() size: UiSize = 'md';
  @Input() label = '';
  @Input() description = '';
  @Input() status: StatusTone = 'neutral';
  @Input() disabled = false;
  @Input() loading = false;
  @Input() open = false;
  @Input() toasts: ToastMessage[] = [];
  @Output() action = new EventEmitter<void>();
  @Output() closed = new EventEmitter<void>();
  @Output() toastDismissed = new EventEmitter<string>();
  @ViewChildren('focusable') private focusable!: QueryList<ElementRef<HTMLElement>>;
  private trigger: HTMLElement | null = null;

  constructor(@Inject(DOCUMENT) private readonly document: Document) {}
  get buttonClass(): string { return `ui-button ${this.variant} ${this.size}`; }
  get statusClass(): string { return `ui-status ${this.status}`; }
  get alertMode(): 'polite' | 'assertive' { return this.status === 'error' ? 'assertive' : 'polite'; }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['open']) {
      if (this.open) { this.trigger = this.document.activeElement instanceof HTMLElement ? this.document.activeElement : null; this.document.body.style.overflow = 'hidden'; }
      else { this.document.body.style.overflow = ''; this.trigger?.focus(); }
    }
  }
  ngAfterViewInit(): void { if (this.open) queueMicrotask(() => this.focusable.first?.nativeElement.focus()); }
  ngOnDestroy(): void { this.document.body.style.overflow = ''; }
  activate(): void { if (!this.disabled && !this.loading) this.action.emit(); }
  close(): void { this.closed.emit(); }
  overlayClose(event: MouseEvent): void { if (event.target === event.currentTarget) this.close(); }
  @HostListener('document:keydown.escape') onEscape(): void { if (this.open) this.close(); }
  @HostListener('document:keydown.tab', ['$event']) trapFocus(event: KeyboardEvent): void {
    if (!this.open || this.focusable.length < 2) return;
    const nodes = this.focusable.toArray().map(item => item.nativeElement);
    const first = nodes[0]; const last = nodes[nodes.length - 1];
    if (event.shiftKey && this.document.activeElement === first) { event.preventDefault(); last.focus(); }
    else if (!event.shiftKey && this.document.activeElement === last) { event.preventDefault(); first.focus(); }
  }
}
