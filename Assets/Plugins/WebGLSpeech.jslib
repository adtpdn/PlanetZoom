/*
 * WebGL Speech Recognition Plugin (Hardened)
 *
 * This version includes a try...catch block to prevent crashes in 
 * unsupported browsers (e.g., Firefox) or restricted iframes (e.g., itch.io).
 *
 */

mergeInto(LibraryManager.library, {
    
    // We need to store these references to use them in the JS callbacks
    $SpeechRecognition: {
        recognition: null,
        gameObjectName: '',
        callbackMethodName: ''
    },

    /**
     * Called from C# (VoiceInputManager.Start) to initialize and start listening.
     */
    StartListening_JS: function (gameObjectName, callbackMethodName) {
        
        try {
            // --- 1. Store C# callback details ---
            var gameObjectNameStr = UTF8ToString(gameObjectName);
            var callbackMethodNameStr = UTF8ToString(callbackMethodName);
            SpeechRecognition.gameObjectName = gameObjectNameStr;
            SpeechRecognition.callbackMethodName = callbackMethodNameStr;
            
            console.log(`WebGLSpeech: Initializing. Will call ${gameObjectNameStr}.${callbackMethodNameStr}`);

            // --- 2. Check for browser support ---
            var SpeechRecognitionAPI = window.SpeechRecognition || window.webkitSpeechRecognition;
            
            if (!SpeechRecognitionAPI) {
                console.error("WebGLSpeech: Browser does not support the Web Speech API. Voice commands will not work.");
                return; // Exit gracefully
            }

            // --- 3. Create and configure the recognition object ---
            var recognition = new SpeechRecognitionAPI();
            SpeechRecognition.recognition = recognition;
            
            recognition.continuous = true;      // Keep listening even after a pause
            recognition.interimResults = false; // We only want final, confident results
            recognition.lang = 'en-US';         // You can change this language code

            /**
             * Fired when the API gets a final result.
             */
            recognition.onresult = function(event) {
                var last = event.results.length - 1;
                var transcript = event.results[last][0].transcript;
                
                console.log('WebGLSpeech: Recognized: ' + transcript);

                try {
                    SendMessage(
                        SpeechRecognition.gameObjectName, 
                        SpeechRecognition.callbackMethodName, 
                        transcript
                    );
                } catch (e) {
                    console.error(`WebGLSpeech: Error sending message to Unity: ${e}`);
                }
            };

            /**
             * Fired on error (e.g., user denies microphone permission).
             */
            recognition.onerror = function(event) {
                console.error('WebGLSpeech: Speech recognition error: ' + event.error);
            };

            /**
             * Fired when recognition stops. We restart it to listen continuously.
             */
            recognition.onend = function() {
                if (SpeechRecognition.recognition) { // Check if we haven't been stopped
                    console.log('WebGLSpeech: Recognition ended, restarting...');
                    recognition.start();
                } else {
                    console.log('WebGLSpeech: Recognition ended, not restarting.');
                }
            };

            // --- 5. Start listening ---
            // This will likely trigger a microphone permission prompt in the browser.
            recognition.start();
            console.log("WebGLSpeech: Recognition started. Awaiting microphone permission...");
        
        } catch (e) {
            // --- CATCH BLOCK ---
            // This will catch the "ReferenceError: SpeechRecognition is not defined"
            // and any other initialization errors.
            console.error("WebGLSpeech: CRITICAL ERROR - Failed to initialize SpeechRecognition API.");
            console.error("This browser may not be supported (e.g., Firefox, Safari) or may have security restrictions (e.g., running in an insecure iframe). Voice commands will be disabled.");
            console.error(e); // Log the original error for debugging
        }
    },

    /**
     * Called from C# (VoiceInputManager.OnDestroy) to stop listening.
     */
    StopListening_JS: function () {
        if (SpeechRecognition.recognition) {
            console.log("WebGLSpeech: Recognition stopped by C#.");
            var recognition = SpeechRecognition.recognition;
            SpeechRecognition.recognition = null; // Clear reference so onend doesn't restart it
            recognition.stop();
        }
    }
});

