using Ofcas.Lk.Api.Client.Core;
using Ofcas.Lk.Api.Client.Ui;
using Ofcas.Lk.Api.Shared;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Ofcas.Lk.Api.Sample.ElevationPartsListExport
{
    public static class Programm
    {
        // Windows helper method to acquire required window handle
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();

        public static void Main()
        {
            // To display UI dialogs via the API a window handle of the client application is necessary
            // This enables the application to know where to display the UI dialogs
            IntPtr applicationHandle = GetConsoleWindow();

            Console.WriteLine("Please enter the path to the launcher executable, e.g. \"C:\\Logikal\\LogikalStarter.exe\"");
            Console.Write("Launcher Path: ");
            string launcherPath = Console.ReadLine();
            launcherPath = launcherPath.Replace("\"", "");

            Console.WriteLine("Please enter the progmode to run as, e.g. \"erp\"");
            Console.Write("Program Mode: ");
            string programMode = Console.ReadLine();

            // Initialize API connection by providing the path to the starter executable (launcher)
            using (IServiceProxyUiResult serviceProxyUiResult = ServiceProxyUiFactory.CreateServiceProxy(launcherPath))
            {
                // The lifetime of API objects is tied to the returned result objects
                // Using the 'using' statement ensures automatic disposal of result objects upon exiting the code block,
                // while alternatively, the result object can be manually freed by invoking the Dispose() method of the result object
                // This ensures that memory leaks are prevented and all API objects are cleaned up correctly
                // See: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/statements/using

                // Get service proxy and start a new api service host process
                IServiceProxyUi serviceProxy = serviceProxyUiResult.ServiceProxyUi;
                using (IResult result = serviceProxy.Start())
                {
                    // Check if method call was successfully processed by the API
                    // and whether user accepted potentially shown dialogs
                    if (result.OperationCode != OperationCode.Accepted)
                    {
                        return;
                    }
                }

                try
                {
                    // Login to API V3 with minimal required parameters
                    var parameters = new Dictionary<string, object>
                    {
                        { WellKnownParameterKey.Login.ProgramMode, programMode },
                        { WellKnownParameterKey.Login.ApplicationHandle, applicationHandle },
                        { WellKnownParameterKey.Login.EnableEventSynchronization, false }
                    };

                    // Check if login is possible with given parameters
                    IOperationInfo operationInfo = serviceProxy.CanLogin(parameters);
                    if (!operationInfo.CanExecute)
                    {
                        Console.WriteLine(operationInfo.ToString());
                        return;
                    }

                    // Login with given parameters
                    using (ICoreObjectResult<ILoginScopeUi> loginScopeResult = serviceProxy.Login(parameters))
                    {
                        if (loginScopeResult.OperationCode != OperationCode.Accepted)
                        {
                            return;
                        }

                        ILoginScopeUi loginScope = loginScopeResult.CoreObject;

                        // Check if project selection is allowed
                        operationInfo = loginScope.CanSelectProject();
                        if (!operationInfo.CanExecute)
                        {
                            Console.WriteLine(operationInfo.ToString());
                            return;
                        }

                        // Select a project for exporting the parts list of an elevation by opening the UI for project selection
                        using (ICoreObjectHierarchyResult<IProjectUi> projectResult = loginScope.SelectProject())
                        {
                            // The SelectProject method returns a hierarchy result object
                            // This ensures that all API objects the project depends on are
                            // provided and also freed when the result object is freed

                            if (projectResult.OperationCode != OperationCode.Accepted)
                            {
                                return;
                            }

                            IProjectUi project = projectResult.CoreObject;

                            // Check if elevation selection is allowed
                            operationInfo = project.CanSelectElevation();
                            if (!operationInfo.CanExecute)
                            {
                                Console.WriteLine(operationInfo.ToString());
                                return;
                            }

                            // Select an elevation to export the parts list of it by opening the UI for elevation selection
                            using (ICoreObjectResult<IElevationUi> elevationResult = project.SelectElevation())
                            {
                                if (elevationResult.OperationCode != OperationCode.Accepted)
                                {
                                    return;
                                }

                                IElevationUi elevation = elevationResult.CoreObject;

                                // Check if retrieval of parts list is allowed for this elevation
                                operationInfo = elevation.CanGetPartsList();
                                if (!operationInfo.CanExecute)
                                {
                                    Console.WriteLine(operationInfo.ToString());
                                    return;
                                }

                                // Retrieves the parts list of the elevation
                                using (IStreamResult streamResult = elevation.GetPartsList())
                                {
                                    if (streamResult.OperationCode != OperationCode.Accepted)
                                    {
                                        return;
                                    }

                                    Stream partsListStream = streamResult.Stream;

                                    // Save the file via the api save file dialog
                                    IFileHandlerUi fileHandler = loginScope.FileHandler;

                                    // Select file to export into
                                    var saveFileDialogParameters = new Dictionary<string, object>
                                        {
                                            { WellKnownParameterKey.LoginScope.FileDialog.Filter, "Sqlite3 Datenbank|*.sqlite3" },
                                            { WellKnownParameterKey.LoginScope.FileDialog.InitialFileName, "erp_export" },
                                            { WellKnownParameterKey.LoginScope.FileDialog.ShowMyComputer, true },
                                            { WellKnownParameterKey.LoginScope.FileDialog.ShowDesktop, true },
                                            { WellKnownParameterKey.LoginScope.FileDialog.ShowDocuments, true },
                                        };

                                    // Check if file save dialog can be displayed for the given parameters
                                    operationInfo = fileHandler.CanShowSaveFileDialog(saveFileDialogParameters);
                                    if (!operationInfo.CanExecute)
                                    {
                                        Console.WriteLine(operationInfo.ToString());
                                        return;
                                    }

                                    // Show file save dialog for the given parameters
                                    using (IFileDataResult fileDataResult = fileHandler.ShowSaveFileDialog(saveFileDialogParameters))
                                    {
                                        if (fileDataResult.OperationCode != OperationCode.Accepted)
                                        {
                                            return;
                                        }

                                        IFileData fileData = fileDataResult.FileData;

                                        // Write the parts list of the elevation into a file
                                        using (FileStream fileStream = File.Create(fileData.Path))
                                        {
                                            partsListStream.CopyTo(fileStream);
                                        }
                                    }

                                }
                            }


                            // Check if all pending operations are finished and logout is possible savely
                            operationInfo = loginScope.CanLogout();
                            if (!operationInfo.CanExecute)
                            {
                                Console.WriteLine(operationInfo.ToString());
                                return;
                            }

                            // Logout user from API
                            using (IResult logoutResult = loginScope.Logout())
                            {
                                if (logoutResult.OperationCode != OperationCode.Accepted)
                                {
                                    // Handle logout failures
                                }
                            }
                        }
                    }
                }
                finally
                {
                    // Shutdown api service host
                    using (IResult stopServiceResult = serviceProxy.Stop())
                    {
                        if (stopServiceResult.OperationCode != OperationCode.Accepted)
                        {
                            // Handle shutdown failures
                        }
                    }
                }
            }
        }
    }
}
