
import {
  createContext,
  useContext,
  useState,
} from "react";

const AuthContext = createContext(null);

const TOKEN_KEY = "qless_access_token";
const USER_KEY = "qless_user";

function getStoredSession() {
  try {
    const accessToken = sessionStorage.getItem(TOKEN_KEY);
    const storedUser = sessionStorage.getItem(USER_KEY);

    if (!accessToken || !storedUser) {
      return {
        user: null,
        accessToken: null,
      };
    }

    return {
      user: JSON.parse(storedUser),
      accessToken,
    };
  } catch {
    sessionStorage.removeItem(TOKEN_KEY);
    sessionStorage.removeItem(USER_KEY);

    return {
      user: null,
      accessToken: null,
    };
  }
}

const initialSession = getStoredSession();

export function AuthProvider({ children }) {
  const [user, setUser] = useState(initialSession.user);
  const [accessToken, setAccessToken] = useState(
    initialSession.accessToken
  );

  const [employeeOnboarding, setEmployeeOnboarding] =
    useState(null);

  function signIn(authResponse) {
    const newUser = authResponse.user;
    const newToken = authResponse.accessToken;

    if (!newUser || !newToken) {
      throw new Error("Invalid authentication response.");
    }

    // Save this tab's authenticated session.
    sessionStorage.setItem(TOKEN_KEY, newToken);
    sessionStorage.setItem(USER_KEY, JSON.stringify(newUser));

    setUser(newUser);
    setAccessToken(newToken);

    setEmployeeOnboarding(null);
  }

  function beginEmployeeOnboarding(response) {
    // An incomplete onboarding session must not retain
    // an earlier authenticated session in this tab.
    sessionStorage.removeItem(TOKEN_KEY);
    sessionStorage.removeItem(USER_KEY);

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

  // Merge display fields (such as an edited name) into the
  // stored user. The JWT itself is unchanged.
  function updateUser(changes) {
    setUser((currentUser) => {
      if (!currentUser) return currentUser;

      const updatedUser = { ...currentUser, ...changes };
      sessionStorage.setItem(USER_KEY, JSON.stringify(updatedUser));

      return updatedUser;
    });
  }

  function signOut() {
    sessionStorage.removeItem(TOKEN_KEY);
    sessionStorage.removeItem(USER_KEY);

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
        updateUser,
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
    throw new Error(
      "useAuth must be used inside AuthProvider"
    );
  }

  return context;
}
