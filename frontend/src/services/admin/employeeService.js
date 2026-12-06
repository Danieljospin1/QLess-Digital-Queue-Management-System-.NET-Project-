
import api from "../../api/api";

const employeeService = {
  async getAll() {
    const response = await api.get("/admin/employees");
    return response.data;
  },

  async create(employeeData) {
    const response = await api.post("/admin/employees", employeeData);
    return response.data;
  },

  async update(employeeId, employeeData) {
    const response = await api.put(
      `/admin/employees/${employeeId}`,
      employeeData
    );
    return response.data;
  },

  async activate(employeeId) {
    const response = await api.patch(
      `/admin/employees/${employeeId}/activate`
    );
    return response.data;
  },

  async deactivate(employeeId) {
    const response = await api.patch(
      `/admin/employees/${employeeId}/deactivate`
    );
    return response.data;
  },


async getAllAssignments() {
  const response = await api.get("/admin/employee-services");
  return response.data;
},

};

export default employeeService;
