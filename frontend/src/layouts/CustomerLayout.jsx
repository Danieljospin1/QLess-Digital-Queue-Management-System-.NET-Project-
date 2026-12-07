import { Outlet } from "react-router-dom";
import CustomerSidebar from "../component/customer/CustomerSidebar";
import "./CustomerLayout.css";

export default function CustomerLayout() {
  return (
    <div className="customer-layout">
      <CustomerSidebar />

      <main className="customer-main">
        <Outlet />
      </main>
    </div>
  );
}