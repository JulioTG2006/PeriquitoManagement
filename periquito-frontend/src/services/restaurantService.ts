import { api } from "./api";
import type { CategoryResponse, DishResponse, KitchenTicketResponse, OrderResponse, SaleConfirmationResponse, TableResponse } from "../types/api";

export const restaurantService = {
  async getTables() {
    const response = await api.get<TableResponse[]>("/tables");
    return response.data;
  },
  async getCategories() {
    const response = await api.get<CategoryResponse[]>("/categories");
    return response.data;
  },
  async getActiveOrders() {
    const response = await api.get<OrderResponse[]>("/orders/active");
    return response.data;
  },
  async getOrder(id: number) {
    const response = await api.get<OrderResponse>(`/orders/${id}`);
    return response.data;
  },
  async getActiveOrderForTable(tableId: number) {
    const response = await api.get<OrderResponse>(`/orders/tables/${tableId}/active`);
    return response.data;
  },
  async createOrder(tableId: number) {
    const response = await api.post<OrderResponse>("/orders", { tableId });
    return response.data;
  },
  async addOrderItem(orderId: number, dishId: number, quantity = 1, observations?: string) {
    const response = await api.post<OrderResponse>(`/orders/${orderId}/items`, { dishId, quantity, observations });
    return response.data;
  },
  async setOrderItemQuantity(orderId: number, detailId: number, quantity: number, observations?: string) {
    const response = await api.put<OrderResponse>(`/orders/${orderId}/items/${detailId}`, { quantity, observations });
    return response.data;
  },
  async removeOrderItem(orderId: number, detailId: number) {
    const response = await api.delete<OrderResponse>(`/orders/${orderId}/items/${detailId}`);
    return response.data;
  },
  async addMiscellaneousItem(orderId: number, payload: { description: string; unitPrice: number; quantity: number; observations?: string }) {
    const response = await api.post<OrderResponse>(`/orders/${orderId}/miscellaneous-items`, payload);
    return response.data;
  },
  async cancelOrder(orderId: number, payload: { reason: string; customReason?: string; notes?: string }) {
    const response = await api.post<OrderResponse>(`/orders/${orderId}/cancel`, payload);
    return response.data;
  },
  async getKitchenTickets(orderId: number) {
    return (await api.get<KitchenTicketResponse[]>(`/orders/${orderId}/kitchen-tickets`)).data;
  },
  async createKitchenTicket(orderId: number, reason?: string) {
    return (await api.post<KitchenTicketResponse>(`/orders/${orderId}/kitchen-tickets`, {
      idempotencyKey: crypto.randomUUID(),
      reason: reason?.trim() || null,
    })).data;
  },
  async completeOrder(orderId: number, payload: { paymentMethod: "Efectivo" | "Yape"; receivedAmount?: number; yapeConfirmed?: boolean; paymentReference?: string }) {
    const response = await api.post<SaleConfirmationResponse>(`/sales/orders/${orderId}/complete`, payload);
    return response.data;
  },
  async getDishes() {
    const response = await api.get<DishResponse[]>("/dishes", {
      params: { isAvailable: true },
    });
    return response.data;
  },
};
