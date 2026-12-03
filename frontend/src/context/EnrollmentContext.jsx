import { createContext, useContext, useState } from "react";

const EnrollmentContext = createContext(null);

export function EnrollmentProvider({ children }) {
  const [enrollmentToken, setEnrollmentToken] = useState(null);

  const clearEnrollment = () => {
    setEnrollmentToken(null);
  };

  return (
    <EnrollmentContext.Provider
      value={{
        enrollmentToken,
        setEnrollmentToken,
        clearEnrollment,
      }}
    >
      {children}
    </EnrollmentContext.Provider>
  );
}

export function useEnrollment() {
  const context = useContext(EnrollmentContext);

  if (!context) {
    throw new Error(
      "useEnrollment must be used inside EnrollmentProvider"
    );
  }

  return context;
}