import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { ArrowLeft, ChefHat, Check, FileDown, Minus, Plus, Printer, ReceiptText, Search, ShoppingBag, Trash2, UtensilsCrossed, X } from "lucide-react";
import { useNavigate, useParams } from "react-router-dom";
import { toast } from "sonner";
import { Modal, SelectField, StatusBadge } from "../../components/admin/AdminUi";
import { EmptyState } from "../../components/EmptyState";
import { ErrorState } from "../../components/ErrorState";
import { LoadingState } from "../../components/LoadingState";
import { useApiResource } from "../../hooks/useApiResource";
import { useAuth } from "../../context/AuthContext";
import { SaleTicket } from "../../components/tickets/SaleTicket";
import { KitchenTicketPreview } from "../../components/tickets/KitchenTicketPreview";
import { PreAccountTicket } from "../../components/tickets/PreAccountTicket";
import type { SaleTicketData } from "../../components/tickets/SaleTicket";
import { getApiErrorMessage } from "../../services/api";
import { restaurantService } from "../../services/restaurantService";
import type { CategoryResponse, DishResponse, KitchenTicketResponse, OrderResponse } from "../../types/api";
import { formatCurrency, formatPeruDateTime } from "../../utils/format";

export function OrderDetailPage() {
  const { id: orderIdParam } = useParams();
  const orderId = Number(orderIdParam);
  const navigate = useNavigate();
  const { user } = useAuth();
  const loadOrder = useCallback(() => restaurantService.getOrder(orderId), [orderId]);
  const loadDishes = useCallback(() => restaurantService.getDishes(), []);
  const loadCategories = useCallback(() => restaurantService.getCategories(), []);
  const orderResource = useApiResource<OrderResponse>(loadOrder);
  const dishesResource = useApiResource<DishResponse[]>(loadDishes);
  const categoriesResource = useApiResource<CategoryResponse[]>(loadCategories);
  const [query, setQuery] = useState("");
  const [categoryId, setCategoryId] = useState("");
  const [pending, setPending] = useState(false);
  const [confirmation, setConfirmation] = useState<"cancel" | "complete" | null>(null);
  const [cashReceived, setCashReceived] = useState("");
  const [paymentMethod, setPaymentMethod] = useState<"Efectivo" | "Yape">("Efectivo");
  const [yapeConfirmed, setYapeConfirmed] = useState(false);
  const [paymentReference, setPaymentReference] = useState("");
  const [cancelReason, setCancelReason] = useState("");
  const [customCancelReason, setCustomCancelReason] = useState("");
  const [cancellationNotes, setCancellationNotes] = useState("");
  const [showMiscellaneous, setShowMiscellaneous] = useState(false);
  const [miscDescription, setMiscDescription] = useState("");
  const [miscPrice, setMiscPrice] = useState("");
  const [miscQuantity, setMiscQuantity] = useState("1");
  const [miscObservations, setMiscObservations] = useState("");
  const [completedSale, setCompletedSale] = useState<SaleTicketData | null>(null);
  const [showTicket, setShowTicket] = useState(false);
  const [autoPrintTicket, setAutoPrintTicket] = useState(false);
  const [preAccountOrder, setPreAccountOrder] = useState<OrderResponse | null>(null);
  const [preAccountPrintedAt, setPreAccountPrintedAt] = useState("");
  const [kitchenTickets, setKitchenTickets] = useState<KitchenTicketResponse[]>([]);
  const [selectedKitchenTicket, setSelectedKitchenTicket] = useState<KitchenTicketResponse | null>(null);
  const [isKitchenReprint, setIsKitchenReprint] = useState(false);
  const [kitchenReason, setKitchenReason] = useState("");
  const [navigateAfterKitchenTicket, setNavigateAfterKitchenTicket] = useState(false);
  const requestLock = useRef(false);

  useEffect(() => {
    let active = true;
    void restaurantService.getKitchenTickets(orderId).then((tickets) => { if (active) setKitchenTickets(tickets); })
      .catch((cause) => { if (active) toast.error("No se pudo cargar el historial de comandas", { description: getApiErrorMessage(cause, "Inténtalo nuevamente.") }); });
    return () => { active = false; };
  }, [orderId]);

  const dishes = useMemo(() => (dishesResource.data ?? []).filter((dish) =>
    (!categoryId || dish.categoryId === Number(categoryId))
    && dish.name.toLocaleLowerCase("es").includes(query.trim().toLocaleLowerCase("es"))),
  [dishesResource.data, categoryId, query]);
  const order = orderResource.data;
  const pendingKitchenLines = useMemo(() => getKitchenChanges(order, kitchenTickets), [order, kitchenTickets]);
  const pendingKitchenCount = pendingKitchenLines.reduce((sum, line) => sum + (line.action === "Preparar" ? line.quantity : 1), 0);

  async function mutate(action: () => Promise<OrderResponse>, successMessage?: string): Promise<boolean> {
    if (requestLock.current) return false;
    requestLock.current = true;
    setPending(true);
    try {
      const updated = await action();
      orderResource.setData(updated);
      if (successMessage) toast.success(successMessage);
      return true;
    } catch (cause) {
      toast.error("No se pudo actualizar el pedido", { description: getApiErrorMessage(cause, "Actualiza el pedido e inténtalo nuevamente.") });
      return false;
    } finally {
      requestLock.current = false;
      setPending(false);
    }
  }

  async function cancelOrder() {
    if (requestLock.current || !order) return;
    requestLock.current = true;
    setPending(true);
    try {
      if (!cancelReason || (cancelReason === "Otro" && !customCancelReason.trim())) return;
      await restaurantService.cancelOrder(order.id, { reason: cancelReason, customReason: customCancelReason.trim() || undefined, notes: cancellationNotes.trim() || undefined });
      const updatedTickets = await restaurantService.getKitchenTickets(order.id);
      setKitchenTickets(updatedTickets);
      const cancellation = [...updatedTickets].reverse().find((ticket) => ticket.type === "Anulacion");
      toast.success(`Pedido #${order.id} cancelado. Mesa liberada.`);
      if (cancellation) {
        setNavigateAfterKitchenTicket(true);
        setIsKitchenReprint(false);
        setSelectedKitchenTicket(cancellation);
      } else navigate("/mesero/mesas", { replace: true });
    } catch (cause) {
      toast.error("No se pudo cancelar el pedido", { description: getApiErrorMessage(cause, "Actualiza el pedido e inténtalo nuevamente.") });
    } finally {
      requestLock.current = false;
      setPending(false);
      setConfirmation(null);
    }
  }

  async function sendKitchenTicket() {
    if (requestLock.current || !order || pendingKitchenCount === 0) return;
    requestLock.current = true;
    setPending(true);
    try {
      const ticket = await restaurantService.createKitchenTicket(order.id, kitchenReason);
      const updatedTickets = await restaurantService.getKitchenTickets(order.id);
      setKitchenTickets(updatedTickets);
      setKitchenReason("");
      setSelectedKitchenTicket(ticket);
      setIsKitchenReprint(false);
      toast.success(`Comanda #${ticket.number} guardada para cocina.`);
    } catch (cause) {
      toast.error("No se pudo enviar la comanda", { description: getApiErrorMessage(cause, "Comprueba los cambios pendientes e inténtalo nuevamente.") });
      await restaurantService.getKitchenTickets(order.id).then(setKitchenTickets).catch(() => undefined);
    } finally {
      requestLock.current = false;
      setPending(false);
    }
  }

  function closeKitchenTicket() {
    setSelectedKitchenTicket(null);
    if (navigateAfterKitchenTicket) {
      setNavigateAfterKitchenTicket(false);
      navigate("/mesero/mesas", { replace: true });
    }
  }

  async function printPreAccount() {
    if (requestLock.current || !order || order.details.length === 0) return;
    requestLock.current = true;
    setPending(true);
    try {
      const currentOrder = await restaurantService.getOrder(order.id);
      if (!["Abierto", "EnPreparacion", "Listo", "Entregado"].includes(currentOrder.status)) {
        throw new Error("El pedido ya no está activo. Actualiza la pantalla antes de emitir la cuenta.");
      }
      if (!currentOrder.details.length) throw new Error("Agrega al menos un producto antes de imprimir la cuenta.");
      setPreAccountOrder(currentOrder);
      setPreAccountPrintedAt(new Date().toISOString());
    } catch (cause) {
      toast.error("No se pudo generar la precuenta", { description: getApiErrorMessage(cause, "Comprueba la conexión y vuelve a intentarlo.") });
    } finally {
      requestLock.current = false;
      setPending(false);
    }
  }

  async function completeOrder() {
    if (requestLock.current || !order || !order.details.length) return;
    const received = Number(cashReceived);
    if (paymentMethod === "Efectivo" && (!Number.isFinite(received) || received < order.total)) return;
    if (paymentMethod === "Yape" && !yapeConfirmed) return;
    requestLock.current = true;
    setPending(true);
    try {
      const sale = await restaurantService.completeOrder(order.id, paymentMethod === "Efectivo"
        ? { paymentMethod, receivedAmount: received }
        : { paymentMethod, yapeConfirmed, paymentReference: paymentReference.trim() || undefined });
      setCompletedSale({
        saleId: sale.id,
        orderId: sale.orderId,
        tableNumber: order.tableNumber,
        waiterName: user?.fullName || user?.username || order.waiterUsername,
        soldAt: sale.soldAt,
        totalAmount: sale.totalAmount,
        paymentMethod: sale.paymentMethod,
        receivedAmount: sale.receivedAmount,
        changeAmount: sale.changeAmount,
        paymentReference: sale.paymentReference,
        details: order.details.map(({ dishName, quantity, unitPrice, subtotal, observations }) => ({ dishName, quantity, unitPrice, subtotal, observations })),
      });
    } catch (cause) {
      toast.error("No se pudo finalizar el pedido", { description: getApiErrorMessage(cause, "Comprueba que el pedido siga activo e inténtalo nuevamente.") });
      await orderResource.reload();
    } finally {
      requestLock.current = false;
      setPending(false);
      setConfirmation(null);
    }
  }

  if (!Number.isSafeInteger(orderId) || orderId <= 0) return <ErrorState message="El número de pedido no es válido." onRetry={() => navigate("/mesero/mesas")} />;
  if (orderResource.loading && !order) return <LoadingState label="Cargando pedido" />;
  if (orderResource.error || !order) return <ErrorState message={orderResource.error ?? "No se encontró el pedido."} onRetry={() => void orderResource.reload()} />;

  return <div className="space-y-5">
    <div className="flex flex-wrap items-end justify-between gap-3"><div><button className="mb-3 inline-flex min-h-10 items-center gap-2 text-sm font-semibold text-slate-500 hover:text-navy" onClick={() => navigate("/mesero/pedidos")} type="button"><ArrowLeft size={17} />Pedidos activos</button><p className="text-sm font-medium text-teal">Atención de mesa {order.tableNumber ?? "—"}</p><h2 className="mt-1 text-2xl font-bold text-navy sm:text-3xl">Pedido #{order.id}</h2><p className="mt-1 text-sm text-slate-500">Iniciado {formatPeruDateTime(order.orderedAt)}</p></div><StatusBadge tone="info">{statusLabel(order.status)}</StatusBadge></div>
    <div className="grid items-start gap-5 xl:grid-cols-[minmax(0,1fr)_400px]">
      <section className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-[minmax(220px,1fr)_250px]"><label className="block text-sm font-semibold text-slate-700">Buscar plato<span className="relative mt-2 block"><Search className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-slate-400" size={17} /><input className="field-input block !pl-11" onChange={(event) => setQuery(event.target.value)} placeholder="Nombre del plato" value={query} /></span></label><SelectField label="Categoría" value={categoryId} onChange={setCategoryId}><option value="">Todas las categorías</option>{(categoriesResource.data ?? []).filter((category) => category.isActive).map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}</SelectField></div>
        {dishesResource.loading && <LoadingState label="Cargando carta disponible" />}{dishesResource.error && <ErrorState message={dishesResource.error} onRetry={() => void dishesResource.reload()} />}
        {!dishesResource.loading && !dishesResource.error && (dishes.length ? <div className="grid gap-3 sm:grid-cols-2 2xl:grid-cols-3">{dishes.map((dish) => <DishCard dish={dish} disabled={pending} key={dish.id} onAdd={() => void mutate(() => restaurantService.addOrderItem(order.id, dish.id))} />)}</div> : <EmptyState title="No se encontraron platos" description="Prueba otro nombre o categoría. Solo aparecen platos disponibles." />)}
      </section>
      <aside className="surface-card overflow-hidden xl:sticky xl:top-5"><header className="flex items-center justify-between border-b border-slate-100 px-5 py-4"><div><p className="text-xs font-semibold uppercase tracking-wide text-slate-400">Mesa {order.tableNumber ?? "Para llevar"}</p><h3 className="mt-1 text-lg font-bold text-navy">Detalle del pedido</h3></div><span className="grid size-10 place-items-center rounded-xl bg-teal/10 text-teal"><ShoppingBag size={19} /></span></header>
        <div className="max-h-[52vh] space-y-4 overflow-y-auto p-4 sm:p-5">{order.details.length ? order.details.map((detail) => {
          const pendingLine = pendingKitchenLines.find((line) => line.sourceOrderDetailId === detail.id);
          const latestSent = [...kitchenTickets].reverse().flatMap((ticket) => ticket.lines).find((line) => line.sourceOrderDetailId === detail.id && line.action !== "Anulacion");
          return <div className="rounded-xl border border-slate-100 p-3" key={detail.id}><div className="flex items-start justify-between gap-2"><div className="min-w-0"><p className="font-semibold text-navy">{detail.dishName}{detail.isCustom && <span className="ml-2 rounded bg-amber-50 px-2 py-0.5 text-[10px] font-bold uppercase text-amber-700">Misceláneo</span>}</p><div className="mt-1 flex flex-wrap gap-1.5 text-[11px] font-semibold">{latestSent && <span className="rounded-full bg-slate-100 px-2 py-0.5 text-slate-600">Enviado: {latestSent.quantity}</span>}{pendingLine && <span className="rounded-full bg-amber-100 px-2 py-0.5 text-amber-800">{pendingLine.action === "Preparar" ? `Pendiente: ${pendingLine.quantity}` : pendingLine.action === "Anulacion" ? "Anulación pendiente" : "Corrección pendiente"}</span>}</div><p className="mt-1 text-xs text-slate-500">{formatCurrency(detail.unitPrice)} por unidad</p><input aria-label={`Observaciones de ${detail.dishName}`} className="field-input mt-2 block min-h-9 text-xs" defaultValue={detail.observations ?? ""} maxLength={1000} onBlur={(event) => { const observations = event.target.value.trim(); if (observations !== (detail.observations ?? "")) void mutate(() => restaurantService.setOrderItemQuantity(order.id, detail.id, detail.quantity, observations || undefined)); }} placeholder="Observaciones (opcional)" /></div><button aria-label={`Retirar ${detail.dishName}`} className="rounded-lg p-2 text-slate-400 hover:bg-rose-50 hover:text-rose-600 disabled:opacity-50" disabled={pending} onClick={() => void mutate(() => restaurantService.removeOrderItem(order.id, detail.id))} type="button"><Trash2 size={17} /></button></div><div className="mt-3 flex items-center justify-between gap-3"><div className="inline-flex items-center rounded-lg border border-slate-200"><button aria-label={`Disminuir ${detail.dishName}`} className="grid size-10 place-items-center text-navy hover:bg-slate-50 disabled:opacity-40" disabled={pending || detail.quantity <= 1} onClick={() => void mutate(() => restaurantService.setOrderItemQuantity(order.id, detail.id, detail.quantity - 1, detail.observations ?? undefined))} type="button"><Minus size={16} /></button><span className="min-w-10 text-center text-sm font-bold text-navy">{detail.quantity}</span><button aria-label={`Aumentar ${detail.dishName}`} className="grid size-10 place-items-center text-navy hover:bg-slate-50 disabled:opacity-40" disabled={pending || (detail.dishId !== null && !(dishesResource.data ?? []).some((dish) => dish.id === detail.dishId))} onClick={() => void mutate(() => restaurantService.setOrderItemQuantity(order.id, detail.id, detail.quantity + 1, detail.observations ?? undefined))} type="button"><Plus size={16} /></button></div><span className="font-bold text-navy">{formatCurrency(detail.subtotal)}</span></div></div>;
        }) : <EmptyState title="Pedido vacío" description="Agrega platos desde la carta para comenzar." />}{pendingKitchenLines.filter((line) => line.action === "Anulacion").map((line) => <div className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-sm" key={`removed-${line.sourceOrderDetailId}`}><p className="font-bold text-rose-800">Anulación pendiente de enviar</p><p className="mt-1 text-rose-700">{line.previousQuantity ?? 0} × {line.itemName}</p></div>)}</div>
        <div className="border-t border-slate-100 bg-slate-50 p-4 sm:p-5"><div className="mb-4 flex items-center justify-between"><span className="font-semibold text-slate-600">Total</span><span className="text-2xl font-bold text-navy">{formatCurrency(order.total)}</span></div><div className="mb-4 rounded-xl border border-teal/20 bg-white p-3"><div className="flex items-center justify-between gap-2"><p className="font-bold text-navy">Comandas de cocina</p><span className="rounded-full bg-amber-100 px-2.5 py-1 text-xs font-bold text-amber-800">{pendingKitchenCount} pendiente(s)</span></div>{pendingKitchenLines.some((line) => line.action !== "Preparar") && <input className="field-input mt-3 min-h-10 text-xs" maxLength={250} onChange={(event) => setKitchenReason(event.target.value)} placeholder="Motivo del cambio (opcional)" value={kitchenReason} />}<button className="button-primary mt-3 min-h-12 w-full" disabled={pending || pendingKitchenCount === 0} onClick={() => void sendKitchenTicket()} type="button"><ChefHat size={18} />{pending ? "Enviando…" : "Enviar comanda a cocina"}</button>{kitchenTickets.length > 0 && <div className="mt-3 space-y-1 border-t border-slate-100 pt-3"><p className="mb-1 text-xs font-bold uppercase tracking-wide text-slate-400">Historial</p>{kitchenTickets.map((ticket) => <button className="flex w-full items-center justify-between rounded-lg px-2 py-2 text-left text-xs hover:bg-slate-50" key={ticket.id} onClick={() => { setSelectedKitchenTicket(ticket); setIsKitchenReprint(true); }} type="button"><span className="font-semibold text-navy">Comanda #{ticket.number} · {ticket.type}</span><span className="text-slate-500">Reimprimir</span></button>)}</div>}</div><div className="grid gap-2"><button className="button-secondary min-h-11 w-full" disabled={pending || order.details.length === 0} onClick={() => void printPreAccount()} type="button"><ReceiptText size={17} />{pending ? "Preparando cuenta…" : "Imprimir cuenta"}</button><button className="button-primary min-h-12 w-full" disabled={pending || order.details.length === 0} onClick={() => { setCashReceived(""); setPaymentMethod("Efectivo"); setYapeConfirmed(false); setPaymentReference(""); setConfirmation("complete"); }} type="button"><Check size={17} />Cobrar pedido</button><button className="button-secondary min-h-11 w-full text-rose-700" disabled={pending} onClick={() => { setCancelReason(""); setCustomCancelReason(""); setCancellationNotes(""); setConfirmation("cancel"); }} type="button"><X size={17} />Cancelar pedido</button></div><p className="mt-3 text-center text-xs text-slate-400">El importe de venta lo confirma el backend; el cálculo de efectivo se valida en caja.</p></div>
      </aside>
    </div>

    {showMiscellaneous && <Modal title="Agregar misceláneo" description="Registra un producto fuera de la carta con su precio acordado." onClose={() => !pending && setShowMiscellaneous(false)}><form className="space-y-4" onSubmit={(event) => { event.preventDefault(); const unitPrice = Number(miscPrice); const quantity = Number(miscQuantity); if (!miscDescription.trim() || !Number.isFinite(unitPrice) || unitPrice <= 0 || !Number.isInteger(quantity) || quantity <= 0) return; void mutate(() => restaurantService.addMiscellaneousItem(order.id, { description: miscDescription.trim(), unitPrice, quantity, observations: miscObservations.trim() || undefined }), "Misceláneo agregado al pedido.").then((saved) => { if (saved) { setShowMiscellaneous(false); setMiscDescription(""); setMiscPrice(""); setMiscQuantity("1"); setMiscObservations(""); } }); }}><label className="block text-sm font-semibold text-slate-700">Descripción<input className="field-input mt-2 block" maxLength={200} onChange={(event) => setMiscDescription(event.target.value)} required value={miscDescription} /></label><div className="grid grid-cols-2 gap-3"><label className="block text-sm font-semibold text-slate-700">Precio unitario (S/)<input className="field-input mt-2 block" min="0.01" onChange={(event) => setMiscPrice(event.target.value)} required step="0.01" type="number" value={miscPrice} /></label><label className="block text-sm font-semibold text-slate-700">Cantidad<input className="field-input mt-2 block" min="1" onChange={(event) => setMiscQuantity(event.target.value)} required step="1" type="number" value={miscQuantity} /></label></div><label className="block text-sm font-semibold text-slate-700">Observaciones (opcional)<textarea className="field-input mt-2 block" maxLength={1000} onChange={(event) => setMiscObservations(event.target.value)} rows={2} value={miscObservations} /></label><p className="rounded-lg bg-teal/5 p-3 text-sm font-semibold text-navy">Subtotal: {formatCurrency((Number(miscPrice) || 0) * (Number(miscQuantity) || 0))}</p><div className="flex justify-end gap-2"><button className="button-secondary" disabled={pending} onClick={() => setShowMiscellaneous(false)} type="button">Cancelar</button><button className="button-primary" disabled={pending} type="submit">{pending ? "Guardando…" : "Agregar al pedido"}</button></div></form></Modal>}
    {confirmation === "cancel" && <Modal title={`Cancelar pedido #${order.id}`} description="El pedido y su detalle se conservarán en el historial." onClose={() => !pending && setConfirmation(null)}><div className="space-y-4"><label className="block text-sm font-semibold text-slate-700">Motivo obligatorio<select className="field-input mt-2 block" onChange={(event) => setCancelReason(event.target.value)} required value={cancelReason}><option value="">Selecciona un motivo</option><option value="ClienteCancelo">El cliente canceló el pedido</option><option value="ErrorRegistro">Error al registrar el pedido</option><option value="FaltaInsumos">Falta de insumos</option><option value="DemoraAtencion">Demora en la atención</option><option value="Otro">Otro motivo</option></select></label>{cancelReason === "Otro" && <label className="block text-sm font-semibold text-slate-700">Describe el motivo<input className="field-input mt-2 block" maxLength={500} onChange={(event) => setCustomCancelReason(event.target.value)} required value={customCancelReason} /></label>}<label className="block text-sm font-semibold text-slate-700">Observaciones adicionales (opcional)<textarea className="field-input mt-2 block" maxLength={500} onChange={(event) => setCancellationNotes(event.target.value)} rows={2} value={cancellationNotes} /></label><div className="flex justify-end gap-2"><button className="button-secondary" disabled={pending} onClick={() => setConfirmation(null)} type="button">Volver</button><button className="button-primary bg-rose-700 hover:bg-rose-800" disabled={pending || !cancelReason || (cancelReason === "Otro" && !customCancelReason.trim())} onClick={() => void cancelOrder()} type="button">{pending ? "Cancelando…" : "Confirmar cancelación"}</button></div></div></Modal>}
    {confirmation === "complete" && <Modal title="Cobrar pedido" description="Selecciona el medio de pago y confirma el cobro." onClose={() => !pending && setConfirmation(null)}><div className="space-y-4"><div className="rounded-xl bg-teal/5 p-4 text-center"><p className="text-sm text-slate-500">Mesa {order.tableNumber} · Pedido #{order.id}</p><p className="mt-1 text-3xl font-bold text-navy">{formatCurrency(order.total)}</p></div><div className="grid grid-cols-2 gap-2"><button className={paymentMethod === "Efectivo" ? "button-primary" : "button-secondary"} onClick={() => setPaymentMethod("Efectivo")} type="button">Efectivo</button><button className={paymentMethod === "Yape" ? "button-primary" : "button-secondary"} onClick={() => setPaymentMethod("Yape")} type="button">Yape</button></div>{paymentMethod === "Efectivo" ? <><label className="block text-sm font-semibold text-slate-700">Efectivo recibido<input className="field-input mt-2 block" inputMode="decimal" min={order.total} onChange={(event) => setCashReceived(event.target.value)} required step="0.01" type="number" value={cashReceived} /></label><div className="flex flex-wrap gap-2">{[20,50,100,200].map((amount) => <button className="button-secondary min-h-9 px-3" key={amount} onClick={() => setCashReceived(String(amount))} type="button">S/ {amount}</button>)}<button className="button-secondary min-h-9 px-3" onClick={() => setCashReceived(order.total.toFixed(2))} type="button">Monto exacto</button></div>{cashReceived && <p className={`rounded-lg p-3 text-sm font-semibold ${Number(cashReceived) < order.total ? "bg-rose-50 text-rose-700" : "bg-emerald-50 text-emerald-800"}`}>{Number(cashReceived) < order.total ? "El efectivo recibido no cubre el total." : `Vuelto: ${formatCurrency(Math.round((Number(cashReceived) - order.total) * 100) / 100)}`}</p>}</> : <><label className="flex items-start gap-3 rounded-lg border p-3 text-sm"><input checked={yapeConfirmed} className="mt-1" onChange={(event) => setYapeConfirmed(event.target.checked)} type="checkbox" /><span>Confirmo manualmente que recibí {formatCurrency(order.total)} por Yape.</span></label><label className="block text-sm font-semibold text-slate-700">Referencia de operación (opcional)<input className="field-input mt-2 block" maxLength={100} onChange={(event) => setPaymentReference(event.target.value)} value={paymentReference} /></label></>}<div className="flex justify-end gap-2"><button className="button-secondary" disabled={pending} onClick={() => setConfirmation(null)} type="button">Volver</button><button className="button-primary" disabled={pending || (paymentMethod === "Efectivo" ? !cashReceived || Number(cashReceived) < order.total : !yapeConfirmed)} onClick={() => void completeOrder()} type="button">{pending ? "Registrando venta…" : "Confirmar cobro"}</button></div></div></Modal>}
    {completedSale && !showTicket && <Modal title={`Venta #${completedSale.saleId} registrada`} description="El pedido se cerró correctamente. ¿Qué deseas hacer con el ticket interno?" onClose={() => { setCompletedSale(null); navigate("/mesero/mesas", { replace: true }); }}><div className="mb-5 rounded-2xl bg-[#EAF7F6] p-5 text-center"><span className="mx-auto grid size-12 place-items-center rounded-full bg-white text-teal"><ReceiptText size={23} /></span><p className="mt-3 text-sm text-slate-600">Mesa {completedSale.tableNumber ?? "Para llevar"} · Pedido #{completedSale.orderId}</p><p className="mt-1 text-3xl font-extrabold text-navy">{formatCurrency(completedSale.totalAmount)}</p></div><div className="grid gap-2 sm:grid-cols-2"><button className="button-primary min-h-11" onClick={() => setShowTicket(true)} type="button"><ReceiptText size={17} />Ver ticket</button><button className="button-secondary min-h-11" onClick={() => { setAutoPrintTicket(true); setShowTicket(true); }} type="button"><Printer size={17} />Imprimir ticket</button><button className="button-secondary min-h-11" onClick={() => { setAutoPrintTicket(true); setShowTicket(true); }} type="button"><FileDown size={17} />Guardar como PDF</button><button className="button-quiet min-h-11" onClick={() => { setCompletedSale(null); navigate("/mesero/mesas", { replace: true }); }} type="button">Regresar a mesas</button></div></Modal>}
    {showTicket && completedSale && <SaleTicket autoPrint={autoPrintTicket} onClose={() => { setShowTicket(false); setAutoPrintTicket(false); }} onBackToTables={() => { setShowTicket(false); setCompletedSale(null); navigate("/mesero/mesas", { replace: true }); }} ticket={completedSale} />}
    {preAccountOrder && <PreAccountTicket order={preAccountOrder} printedAt={preAccountPrintedAt} waiterName={user?.fullName ?? user?.username ?? order.waiterUsername} onClose={() => setPreAccountOrder(null)} />}
    {selectedKitchenTicket && <KitchenTicketPreview isReprint={isKitchenReprint} onClose={closeKitchenTicket} ticket={selectedKitchenTicket} />}
  </div>;
}

function DishCard({ dish, disabled, onAdd }: { dish: DishResponse; disabled: boolean; onAdd: () => void }) {
  return <article className="surface-card flex min-h-48 flex-col p-4 sm:p-5"><span className="grid size-10 place-items-center rounded-xl bg-teal/10 text-teal"><UtensilsCrossed size={19} /></span><p className="mt-3 text-xs font-bold uppercase tracking-wide text-teal">{dish.categoryName}</p><h3 className="mt-1 text-base font-bold text-navy">{dish.name}</h3>{dish.description && <p className="mt-2 line-clamp-2 flex-1 text-sm text-slate-500">{dish.description}</p>}<div className="mt-auto flex items-end justify-between gap-3 pt-4"><span className="text-lg font-bold text-navy">{formatCurrency(dish.price)}</span><button className="button-primary min-h-11 px-3" disabled={disabled || !dish.isAvailable} onClick={onAdd} type="button"><Plus size={17} />Agregar</button></div></article>;
}

function statusLabel(status: string) {
  const labels: Record<string, string> = { Abierto: "Abierto", EnPreparacion: "En preparación", Listo: "Listo", Entregado: "Entregado" };
  return labels[status] ?? status;
}

function getKitchenChanges(order: OrderResponse | null | undefined, tickets: KitchenTicketResponse[]) {
  if (!order) return [];
  const latest = new Map<number, KitchenTicketResponse["lines"][number]>();
  for (const ticket of [...tickets].sort((a, b) => a.number - b.number))
    for (const line of ticket.lines) latest.set(line.sourceOrderDetailId, line);

  const changes: { sourceOrderDetailId: number; itemName: string; action: "Preparar" | "Correccion" | "Anulacion"; quantity: number; previousQuantity: number | null }[] = [];
  const currentIds = new Set(order.details.map((detail) => detail.id));
  for (const detail of order.details) {
    const previous = latest.get(detail.id);
    if (!previous || previous.action === "Anulacion") {
      changes.push({ sourceOrderDetailId: detail.id, itemName: detail.dishName, action: "Preparar", quantity: detail.quantity, previousQuantity: previous?.quantity ?? null });
    } else if (previous.quantity !== detail.quantity || previous.observations !== detail.observations) {
      changes.push({ sourceOrderDetailId: detail.id, itemName: detail.dishName, action: "Correccion", quantity: detail.quantity, previousQuantity: previous.quantity });
    }
  }
  for (const [id, line] of latest) {
    if (line.action !== "Anulacion" && !currentIds.has(id))
      changes.push({ sourceOrderDetailId: id, itemName: line.itemName, action: "Anulacion", quantity: 0, previousQuantity: line.quantity });
  }
  return changes;
}
