export interface DashboardSummary {
  completedOrders: number;
  revenue: number;
  grossProfit: number | null;
  cost: number | null;
  averageTicket: number;
}

export interface DashboardDailySales {
  date: string;
  salesCount: number;
  revenue: number;
  grossProfit: number | null;
  cost: number | null;
}

export interface DashboardProductSales {
  dishId: number | null;
  dishName: string;
  quantitySold: number;
  revenue: number;
  cost: number | null;
  grossProfit: number | null;
}

export interface DashboardCurrentStatus {
  availableTables: number;
  occupiedTables: number;
  activeOrders: number;
  lowStockIngredients: number;
}

export interface DashboardResponse {
  fromDate: string | null;
  toDate: string | null;
  summary: DashboardSummary;
  dailySales: DashboardDailySales[];
  topFiveDishes: DashboardProductSales[];
  productSales: DashboardProductSales[];
  currentStatus: DashboardCurrentStatus;
  paymentSummary: { cash: number; yape: number };
}

export interface TableResponse {
  id: number;
  tableNumber: number;
  capacity: number;
  status: string;
}

export interface CategoryResponse {
  id: number;
  name: string;
  isActive: boolean;
}

export interface DishResponse {
  id: number;
  categoryId: number;
  categoryName: string;
  name: string;
  description: string | null;
  price: number;
  isAvailable: boolean;
}

export interface OrderDetailResponse {
  id: number;
  dishId: number | null;
  dishName: string;
  quantity: number;
  unitPrice: number;
  subtotal: number;
  observations: string | null;
  isCustom: boolean;
}

export interface OrderResponse {
  id: number;
  tableId: number | null;
  tableNumber: number | null;
  waiterId: number;
  waiterUsername: string;
  orderedAt: string;
  closedAt: string | null;
  status: string;
  total: number;
  details: OrderDetailResponse[];
}

export interface KitchenTicketLineResponse {
  sourceOrderDetailId: number;
  action: "Preparar" | "Correccion" | "Anulacion";
  itemName: string;
  quantity: number;
  previousQuantity: number | null;
  observations: string | null;
  previousObservations: string | null;
  referenceTicketNumber: number | null;
}

export interface KitchenTicketResponse {
  id: number;
  number: number;
  orderId: number;
  tableNumber: number | null;
  waiterName: string;
  createdAt: string;
  type: "Inicial" | "Adicional" | "Correccion" | "Anulacion";
  createdBy: string;
  reason: string | null;
  lines: KitchenTicketLineResponse[];
  isReplay: boolean;
}

export interface SaleConfirmationResponse {
  id: number;
  orderId: number;
  soldAt: string;
  totalAmount: number;
  paymentMethod: "Efectivo" | "Yape";
  receivedAmount: number;
  changeAmount: number;
  paymentReference: string | null;
}

export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
}
