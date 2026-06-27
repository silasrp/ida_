import { createTheme } from "@mui/material";



     const theme = createTheme({

           palette: {

             mode: "dark",

             background: {

               default: "#0B1120",

               paper: "#111827",

             },

             primary: { main: "#2563EB" },

             warning: { main: "#F59E0B" },

             error: { main: "#EF4444" },

             text: {

                 primary: "#E5E7EB", 
                 secondary: "#9CA3AF",

                          },

                    },

                shape: { borderRadius: 10 },

              });



     export default theme; 