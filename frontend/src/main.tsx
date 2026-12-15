import React from 'react';
import ReactDOM from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import { PrimeReactProvider } from 'primereact/api';
import 'primereact/resources/themes/lara-light-green/theme.css';
import 'primereact/resources/primereact.min.css';
import 'primeicons/primeicons.css';
import './styles.css';
import './ui/workspaces.css';
import './ui/community.css';
import { App } from './ui/App';
import { AuthProvider } from './auth/AuthContext';

ReactDOM.createRoot(document.getElementById('root')!).render(<React.StrictMode><PrimeReactProvider><BrowserRouter><AuthProvider><App /></AuthProvider></BrowserRouter></PrimeReactProvider></React.StrictMode>);
