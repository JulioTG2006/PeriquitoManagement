import { lazy, Suspense } from "react";
import { Navigate, Outlet, Route, Routes } from "react-router-dom";
import { toast } from "sonner";
import { RefreshCw, WifiOff } from "lucide-react";
import { useAuth } from "../context/AuthContext";
import { AdminLayout } from "../layouts/AdminLayout";
import { WaiterLayout } from "../layouts/WaiterLayout";
import { LoginPage } from "../pages/LoginPage";
import { LoadingState } from "../components/LoadingState";
import { CategoriesPage } from "../pages/admin/CategoriesPage";
import { DishesPage } from "../pages/admin/DishesPage";
import { TablesPage } from "../pages/admin/TablesPage";
import { OrdersPage } from "../pages/admin/OrdersPage";
import { SalesPage } from "../pages/admin/SalesPage";
import { InventoryPage } from "../pages/admin/InventoryPage";
import { ReportsPage } from "../pages/admin/ReportsPage";
import { UsersPage } from "../pages/admin/UsersPage";
import { CashPage } from "../pages/admin/CashPage";
import { WaiterTablesPage } from "../pages/waiter/WaiterTablesPage";
import { ActiveOrdersPage } from "../pages/waiter/ActiveOrdersPage";
import { MenuPage } from "../pages/waiter/MenuPage";
import { ProfilePage } from "../pages/waiter/ProfilePage";
import { OrderDetailPage } from "../pages/waiter/OrderDetailPage";
import { roleLandingPath } from "../utils/format";

const DashboardPage = lazy(() => import("../pages/admin/DashboardPage").then((module) => ({ default: module.DashboardPage })));

function Authenticated({ allowedRole }: { allowedRole?: "Administrador" | "Mesero" }) {
  const { isAuthenticated, user, isInitializing, connectionUnavailable, retrySession } = useAuth();
  if (isInitializing && !isAuthenticated) return <LoadingState label="Restaurando sesión" />;
  if (connectionUnavailable && !isAuthenticated) return <SessionRecovery onRetry={() => void retrySession()} />;
  if (!isAuthenticated || !user) return <Navigate to="/login" replace />;
  if (allowedRole && user.role !== allowedRole) {
    toast.error("Acceso denegado", { description: "Tu rol no puede abrir esta sección." });
    return <Navigate to={roleLandingPath(user.role)} replace />;
  }
  return <Outlet />;
}

function HomeRedirect() {
  const { isAuthenticated, user, isInitializing, connectionUnavailable, retrySession } = useAuth();
  if (isInitializing && !isAuthenticated) return <LoadingState label="Restaurando sesión" />;
  if (connectionUnavailable && !isAuthenticated) return <SessionRecovery onRetry={() => void retrySession()} />;
  return <Navigate to={isAuthenticated && user ? roleLandingPath(user.role) : "/login"} replace />;
}

function SessionRecovery({ onRetry }: { onRetry: () => void }) {
  return <main className="grid min-h-screen place-items-center bg-canvas p-5"><section className="surface-card max-w-md p-8 text-center"><WifiOff className="mx-auto text-amber" size={34}/><h1 className="mt-4 text-xl font-bold text-navy">No hay conexión con el servidor</h1><p className="mt-2 text-sm leading-6 text-slate-600">Tu sesión no se cerró. Comprueba tu conexión y vuelve a intentar restaurarla.</p><button className="button-primary mt-5" onClick={onRetry} type="button"><RefreshCw size={16}/>Volver a intentar</button></section></main>;
}

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/" element={<HomeRedirect />} />
      <Route path="/login" element={<LoginPage />} />
      <Route element={<Authenticated allowedRole="Administrador" />}>
        <Route path="/admin" element={<AdminLayout />}>
          <Route index element={<Navigate to="dashboard" replace />} />
          <Route path="dashboard" element={<Suspense fallback={<LoadingState label="Abriendo dashboard" />}><DashboardPage /></Suspense>} />
          <Route path="platos" element={<DishesPage />} />
          <Route path="categorias" element={<CategoriesPage />} />
          <Route path="mesas" element={<TablesPage />} />
          <Route path="pedidos" element={<OrdersPage />} />
          <Route path="ventas" element={<SalesPage />} />
          <Route path="caja" element={<CashPage />} />
          <Route path="inventario" element={<InventoryPage />} />
          <Route path="reportes" element={<ReportsPage />} />
          <Route path="usuarios" element={<UsersPage />} />
        </Route>
      </Route>
      <Route element={<Authenticated allowedRole="Mesero" />}>
        <Route path="/mesero" element={<WaiterLayout />}>
          <Route index element={<Navigate to="mesas" replace />} />
          <Route path="mesas" element={<WaiterTablesPage />} />
          <Route path="pedidos" element={<ActiveOrdersPage />} />
          <Route path="pedidos/:id" element={<OrderDetailPage />} />
          <Route path="carta" element={<MenuPage />} />
          <Route path="perfil" element={<ProfilePage />} />
        </Route>
      </Route>
      <Route path="*" element={<HomeRedirect />} />
    </Routes>
  );
}
