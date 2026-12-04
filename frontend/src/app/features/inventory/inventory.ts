import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { InventoryItem, LowStockAlert, Stock, Warehouse } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';

@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [FormsModule, DecimalPipe, Alert, PageHeader, Pager],
  templateUrl: './inventory.html',
  styleUrl: './inventory.css'
})
export class Inventory {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly tab = signal<'stock' | 'items' | 'low'>('stock');
  readonly error = signal('');
  readonly pageSize = 20;

  readonly stock = signal<Stock[]>([]);
  readonly stockTotal = signal(0);
  readonly stockPage = signal(1);
  warehouseID: number | null = null;
  readonly warehouses = signal<Warehouse[]>([]);

  readonly items = signal<InventoryItem[]>([]);
  readonly itemTotal = signal(0);
  readonly itemPage = signal(1);
  search = '';

  readonly low = signal<LowStockAlert[]>([]);
  readonly lowCount = computed(() => this.low().length);

  constructor() {
    this.loadStock(1);
    this.loadItems(1);
    this.api.lowStock().subscribe({ next: (l) => this.low.set(l), error: () => undefined });
    if (this.auth.hasPermission('Inventory.View')) this.api.warehouses().subscribe({ next: (w) => this.warehouses.set(w), error: () => undefined });
  }

  loadStock(page = this.stockPage()): void {
    this.stockPage.set(page);
    this.api.inventoryStock({ warehouseId: this.warehouseID, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.stock.set(r.items); this.stockTotal.set(r.totalCount); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  loadItems(page = this.itemPage()): void {
    this.itemPage.set(page);
    this.api.inventoryItems({ search: this.search, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.items.set(r.items); this.itemTotal.set(r.totalCount); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
