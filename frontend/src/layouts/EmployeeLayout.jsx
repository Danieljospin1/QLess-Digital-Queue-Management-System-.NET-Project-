import { Outlet } from "react-router-dom";
import EmployeeSidebar from "../component/Employee/EmployeeSidebar";
import "./EmployeeLayout.css";

export default function EmployeeLayout() {
  return (
    <div className="employee-layout">
      <EmployeeSidebar />

      <main className="employee-main">
        <Outlet />
      </main>
    </div>
  );
}