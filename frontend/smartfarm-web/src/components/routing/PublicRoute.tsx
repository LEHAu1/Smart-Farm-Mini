import { Navigate, useLocation } from 'react-router-dom';
import { useAuth } from '../../contexts/AuthContext';
import { AiLoader } from '../common/AiLoader';

export default function PublicRoute({ children }: { children: React.ReactElement }) {
  const { isAuthenticated, isLoading } = useAuth();
  const location = useLocation();

  if (isLoading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-canvas">
        <AiLoader size={0.8} label="Đang khởi tạo hệ thống..." />
      </div>
    );
  }

  if (isAuthenticated) {
    const searchParams = new URLSearchParams(location.search);
    const returnUrl = searchParams.get('returnUrl');
    const destination = returnUrl ? decodeURIComponent(returnUrl) : '/dashboard';
    return <Navigate to={destination} replace />;
  }

  return children;
}

