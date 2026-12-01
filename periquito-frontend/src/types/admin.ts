export interface CategoryDto {
  id: number;
  name: string;
  isActive: boolean;
}

export interface AdminDishDto {
  id: number;
  categoryId: number;
  categoryName: string;
  name: string;
  description: string | null;
  price: number;
  cost: number;
  isAvailable: boolean;
}

export interface TableDto {
  id: number;
  tableNumber: number;
  capacity: number;
  status: string;
}

export interface AdminOrderDetailDto {
  id: number;
  dishId: number | null;
  dishName: string;
  quantity: number;
  unitPrice: number;
  unitCost: number | null;
  subtotal: number;
  observations: string | null;
  isCustom: boolean;
}

export interface AdminOrderDto {
  id: number;
  tableId: number | null;
  tableNumber: number | null;
  waiterId: number;
  waiterUsername: string;
  orderedAt: string;
  closedAt: string | null;
  status: string;
  total: number;
  totalCost: number | null;
  details: AdminOrderDetailDto[];
  cancellationReason?: string | null;
  cancellationDetails?: string | null;
  cancellationNotes?: string | null;
  cancelledAt?: string | null;
  cancelledBy?: string | null;
}

export interface SaleDto {
  id: number;
  orderId: number;
  soldAt: string;
  totalAmount: number;
  grossProfit: number | null;
  totalCost: number | null;
  tableNumber: number | null;
  waiterName: string;
  details: SaleDetailDto[];
  paymentMethod: "Efectivo" | "Yape" | null;
  receivedAmount: number | null;
  changeAmount: number | null;
  paymentReference: string | null;
}

export interface CashSessionDto {
  id: number; openedAt: string; openedBy: string; openingCash: number; openingNotes: string | null;
  closedAt: string | null; closedBy: string | null; salesCount: number; cashSales: number; yapeSales: number;
  totalSales: number; cashInflows: number; cashWithdrawals: number; expectedCash: number;
  countedCash: number | null; verifiedYape: number | null; cashDifference: number | null; yapeDifference: number | null;
  closingNotes: string | null; differenceReason: string | null; isOpen: boolean;
  movements?: { id: number; movementType: string; amount: number; reason: string; createdAt: string; createdBy: string }[] | null;
}

export interface SaleDetailDto {
  id: number;
  dishId: number | null;
  dishName: string;
  quantity: number;
  unitPrice: number;
  unitCost: number | null;
  subtotal: number;
  observations: string | null;
  isCustom: boolean;
}

export interface IngredientDto {
  id: number;
  name: string;
  unitOfMeasure: string;
  currentStock: number;
  minimumStock: number;
  isActive: boolean;
  isLowStock: boolean;
}

export interface InventoryMovementDto {
  id: number;
  ingredientId: number;
  ingredientName: string;
  unitOfMeasure: string;
  movementType: "Entrada" | "Salida";
  quantity: number;
  occurredAt: string;
  reason: string | null;
  userId: number | null;
  responsibleUsername: string | null;
}

export interface InventoryMovementResultDto {
  movement: InventoryMovementDto;
  currentStock: number;
}

export interface UserDto {
  id: number;
  username: string;
  fullName: string;
  role: string;
  isActive: boolean;
  createdAt: string;
}

export interface SaleReportQuery {
  fromUtc?: string;
  toUtc?: string;
  paymentMethod?: "Efectivo" | "Yape";
}

export interface InventoryMovementQuery extends SaleReportQuery {
  ingredientId?: number;
  movementType?: "Entrada" | "Salida";
}
