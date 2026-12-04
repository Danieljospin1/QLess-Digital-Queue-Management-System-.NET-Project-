
import { createContext, useContext, useState } from "react";

const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [accessToken, setAccessToken] = useState(null);

  // Temporary employee MFA onboarding state.
  // This is NOT an access token and must not authorize normal API requests.
  const [employeeOnboarding, setEmployeeOnboarding] = useState(null);

  function signIn(authResponse) {
    setUser(authResponse.user);
    setAccessToken(authResponse.accessToken);

    // Clear any incomplete onboarding state after successful login.
    setEmployeeOnboarding(null);
  }

  function beginEmployeeOnboarding(response) {
    setUser(null);
    setAccessToken(null);

    setEmployeeOnboarding({
      onboardingToken: response.onboardingToken,
      user: response.user,
    });
  }

  function clearEmployeeOnboarding() {
    setEmployeeOnboarding(null);
  }

  function signOut() {
    setUser(null);
    setAccessToken(null);
    setEmployeeOnboarding(null);
  }

  return (
    <AuthContext.Provider
      value={{
        user,
        accessToken,
        employeeOnboarding,
        signIn,
        signOut,
        beginEmployeeOnboarding,
        clearEmployeeOnboarding,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error("useAuth must be used inside AuthProvider");
  }

  return context;
}
