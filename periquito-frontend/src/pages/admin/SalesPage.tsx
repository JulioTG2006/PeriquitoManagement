import { useCallback, useMemo, useState } from "react";
import { ArrowUpRight, Banknote, CircleDollarSign, Coins, Eye, ReceiptText } from "lucide-react";
import { DataTable, Modal, PageTitle } from "../../components/admin/AdminUi";
import { DateRangeControls, rangeForPreset, type DateRangeValue } from "../../components/admin/DateRangeControls";
import { ErrorState } from "../../components/ErrorState";
import { LoadingState } from "../../components/LoadingState";
import { MetricCard } from "../../components/MetricCard";
import { useApiResource } from "../../hooks/useApiResource";
import { adminService } from "../../services/adminService";
import type { DashboardResponse } from "../../types/api";
import type { SaleDto } from "../../types/admin";
import { SaleTicket } from "../../components/tickets/SaleTicket";
import type { SaleTicketData } from "../../components/tickets/SaleTicket";
import { formatCurrency, formatPeruDateTime, peruLocalDateTimeToUtc } from "../../utils/format";

interface SalesData { sales: SaleDto[]; dashboard: DashboardResponse }

export function SalesPage() {
  const [range, setRange] = useState<DateRangeValue>(() => rangeForPreset("week"));
  const [paymentMethod, setPaymentMethod] = useState<"" | "Efectivo" | "Yape">("");
  const load = useCallback(async (): Promise<SalesData> => {
    const salesParams = range.fromDate && range.toDate ? { fromUtc: peruLocalDateTimeToUtc(range.fromDate), toUtc: peruLocalDateTimeToUtc(range.toDate, true) } : {};
    const [sales, dashboard] = await Promise.all([adminService.sales({ ...salesParams, ...(paymentMethod ? { paymentMethod } : {}) }), adminService.dashboard(range)]);
    return { sales, dashboard };
  }, [range, paymentMethod]);
  const { data, loading, error, reload } = useApiResource<SalesData>(load);
  const [selected, setSelected] = useState<SaleDto | null>(null);
  const [ticket, setTicket] = useState<SaleTicketData | null>(null);
  const rows = useMemo(() => data?.sales ?? [], [data]);

  return <div className="space-y-6">
    <PageTitle title="Ventas" description="Historial y resumen financiero consultados desde la API." actions={<select aria-label="Filtrar por medio de pago" className="field-input sm:w-52" onChange={(event) => setPaymentMethod(event.target.value as typeof paymentMethod)} value={paymentMethod}><option value="">Todos los medios</option><option value="Efectivo">Efectivo</option><option value="Yape">Yape</option></select>} />
    <DateRangeControls onApply={setRange} />
    {loading && <LoadingState label="Consultando ventas" />}{error && <ErrorState message={error} onRetry={() => void reload()} />}
    {!loading && !error && data && <>
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4"><MetricCard label="Ingresos del período" value={formatCurrency(data.dashboard.summary.revenue)} note={`${data.dashboard.summary.completedOrders} pedidos completados`} icon={Banknote} tone="teal" /><MetricCard label="Costos del período" value={maybeCurrency(data.dashboard.summary.cost)} note="Resumen financiero de Dashboard API" icon={Coins} tone="amber" /><MetricCard label="Ganancia bruta" value={maybeCurrency(data.dashboard.summary.grossProfit)} note="Valor devuelto por la API" icon={ArrowUpRight} tone="navy" /><MetricCard label="Ticket promedio" value={formatCurrency(data.dashboard.summary.averageTicket)} note="Período seleccionado" icon={CircleDollarSign} tone="blue" /></div>
      <DataTable rows={rows} rowKey={(sale) => sale.id} emptyTitle="Sin ventas en este período" emptyDescription="Prueba otro rango de fechas." columns={[
        { key: "sale", title: "Venta", render: (sale) => <span className="font-bold text-navy">#{sale.id}</span> },
        { key: "order", title: "Pedido", render: (sale) => `#${sale.orderId}` },
        { key: "date", title: "Fecha y hora (Perú)", render: (sale) => formatPeruDateTime(sale.soldAt) },
        { key: "table", title: "Mesa", render: (sale) => sale.tableNumber == null ? "—" : `Mesa ${sale.tableNumber}` },
        { key: "waiter", title: "Mesero", render: (sale) => sale.waiterName },
        { key: "revenue", title: "Ingresos", render: (sale) => <span className="font-semibold text-navy">{formatCurrency(sale.totalAmount)}</span> },
        { key: "payment", title: "Medio de pago", render: (sale) => sale.paymentMethod ?? "Sin registro histórico" },
        { key: "cost", title: "Costo", render: (sale) => maybeCurrency(sale.totalCost) },
        { key: "profit", title: "Ganancia bruta", render: (sale) => <span className="font-semibold text-teal">{maybeCurrency(sale.grossProfit)}</span> },
        { key: "detail", title: "Detalle", className: "text-right", render: (sale) => <button aria-label={`Ver venta ${sale.id}`} className="button-quiet text-teal" onClick={() => setSelected(sale)} type="button"><Eye size={16} />Ver</button> },
        { key: "ticket", title: "Ticket", className: "text-right", render: (sale) => <button aria-label={`Ver ticket de venta ${sale.id}`} className="button-quiet text-teal" onClick={() => setTicket(toTicket(sale))} type="button"><ReceiptText size={16} />Ticket</button> },
      ]} />
    </>}
    {selected && <Modal title={`Venta #${selected.id}`} description={`Pedido #${selected.orderId}`} onClose={() => setSelected(null)} size="lg"><dl className="mb-6 space-y-4 text-sm"><Row label="Fecha y hora (Perú)" value={formatPeruDateTime(selected.soldAt)} /><Row label="Mesa" value={selected.tableNumber == null ? "Sin mesa asignada" : `Mesa ${selected.tableNumber}`} /><Row label="Mesero" value={selected.waiterName} /><Row label="Ingresos" value={formatCurrency(selected.totalAmount)} /><Row label="Medio de pago" value={selected.paymentMethod ?? "Sin registro histórico"} />{selected.paymentMethod === "Efectivo" && <><Row label="Efectivo recibido" value={selected.receivedAmount == null ? "—" : formatCurrency(selected.receivedAmount)} /><Row label="Vuelto" value={selected.changeAmount == null ? "—" : formatCurrency(selected.changeAmount)} /></>}{selected.paymentReference && <Row label="Referencia" value={selected.paymentReference} />}<Row label="Costo histórico" value={maybeCurrency(selected.totalCost)} /><Row label="Ganancia bruta" value={maybeCurrency(selected.grossProfit)} /></dl><h4 className="mb-3 font-bold text-navy">Platos vendidos</h4><div className="overflow-x-auto rounded-xl border border-slate-200"><table className="w-full min-w-[650px] text-left text-sm"><thead className="bg-slate-50 text-xs uppercase text-slate-500"><tr><th className="px-4 py-3">Plato</th><th className="px-4 py-3">Cantidad</th><th className="px-4 py-3">Precio unitario</th><th className="px-4 py-3">Costo unitario</th><th className="px-4 py-3">Subtotal</th></tr></thead><tbody>{selected.details.map((detail) => <tr className="border-t border-slate-100" key={detail.id}><td className="px-4 py-3 font-medium text-navy">{detail.dishName}{detail.observations && <span className="mt-1 block text-xs font-normal text-slate-500">Observaciones: {detail.observations}</span>}</td><td className="px-4 py-3">{detail.quantity}</td><td className="px-4 py-3">{formatCurrency(detail.unitPrice)}</td><td className="px-4 py-3">{detail.unitCost == null ? "No disponible" : formatCurrency(detail.unitCost)}</td><td className="px-4 py-3 font-semibold">{formatCurrency(detail.subtotal)}</td></tr>)}</tbody></table></div></Modal>}
    {ticket && <SaleTicket onClose={() => setTicket(null)} ticket={ticket} />}
  </div>;
}

function maybeCurrency(value: number | null) { return value == null ? "No disponible: costo desconocido" : formatCurrency(value); }

function Row({ label, value }: { label: string; value: string }) { return <div className="flex justify-between gap-4 border-b border-slate-100 pb-3"><dt className="text-slate-500">{label}</dt><dd className="text-right font-semibold text-navy">{value}</dd></div>; }

function toTicket(sale: SaleDto): SaleTicketData {
  return {
    saleId: sale.id,
    orderId: sale.orderId,
    tableNumber: sale.tableNumber,
    waiterName: sale.waiterName,
    soldAt: sale.soldAt,
    totalAmount: sale.totalAmount,
    paymentMethod: sale.paymentMethod,
    receivedAmount: sale.receivedAmount,
    changeAmount: sale.changeAmount,
    paymentReference: sale.paymentReference,
    details: sale.details.map(({ dishName, quantity, unitPrice, subtotal, observations }) => ({ dishName, quantity, unitPrice, subtotal, observations })),
  };
}
