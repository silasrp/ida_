
# import requests
# import json
# from logger import setup_logger

# logger = setup_logger()

# # Function to get client secret from CyberArk
# def get_mule_client_secret_cyberark(account_name):
#     try:
#         cyberark_app_id = "Azure_OpenAI_API_Dev_APP"
#         reason_for_checkout = "Automated checkout to get client secret of mule endpoint"
#         cyberark_safe_name = "Azure_OpenAI_API_Dev"
#         cyberark_api_url = f"https://cyberark.mfs.com/AIMWebService/api/accounts?AppID={cyberark_app_id}&Reason={reason_for_checkout}&Query=Safe={cyberark_safe_name};Object={account_name}"
#         cyberark_get_response = requests.get(cyberark_api_url).json()
#         logger.info(f"Successfully obtained secret from CyberArk")
#         return cyberark_get_response['Content']
#     except Exception as e:
#         logger.exception(f"Exception occurred while accessing CyberArk safe : {e} ")
#         return None

# # Function to get Azure OpenAI key from CyberArk
# def get_aoai_key_cyberark(account_name):
#     try:
#         cyberark_app_id = "Azure_OpenAI_API_Dev_APP"
#         reason_for_checkout = "Automated checkout to get Open AI API Key mfschatgptdev resource"
#         cyberark_safe_name = "Azure_OpenAI_API_Dev"
#         cyberark_api_url = f"https://cyberark.mfs.com/AIMWebService/api/accounts?AppID={cyberark_app_id}&Reason={reason_for_checkout}&Query=Safe={cyberark_safe_name};Object={account_name}"
#         cyberark_get_response = requests.get(cyberark_api_url).json()
#         logger.info("Successfully obtained Azure OpenAI key from CyberArk")
#         return cyberark_get_response['Content']
#     except Exception as e:
#         logger.exception(f"Exception occurred while accessing CyberArk safe - {e} ")
#         return None

# # Function to enrich message with GPT response
# def enrich_with_gpt(message):
#     # PROD Mule API Client ID
#     mule_openai_api_client_id = "dc-g7ap1ke6s9t60lpjtwlvppvbi"  # PROD Mule Client ID

#     # Getting client secret for the Mule API Authentication from CyberArk
#     cyberark_mule_account_name = "STAGE_MULE_AOAI_API_CLIENT_ID_dc-g7ap1ke6s9t60lpjtwlvppvbi"  # PROD Mule Client ID CyberArk Account Name
#     mule_openai_api_client_secret = get_mule_client_secret_cyberark(cyberark_mule_account_name)

#     # Getting Azure OpenAI API Key from CyberArk
#     cyberark_aoai_object_name = "APIKEY_mfs-ai-svcs-api-stg"
#     open_ai_api_key = get_aoai_key_cyberark(cyberark_aoai_object_name)

#     # Azure Open AI End Point and Model Deployment
#     az_open_ai_end_point = "mfs-ai-svcs-api-stg.cognitiveservices.azure.com"
#     model_deployment_name = "deploy-gpt-5"  # "deploy-gpt-4o" or "deploy-gpt-5"

#     # Azure Open AI Model Version
#     open_ai_model_version = "2024-12-01-preview"

#     # PROD Mule API EndPoint
#     mule_openai_api_url = f"https://apigateway-stage.mfs.com:443/ECP/git-aoai-sapi/v1/chat-completions?deploymentId={model_deployment_name}&apiKey={open_ai_api_key}&apiVersion={open_ai_model_version}&openAiEndPoint={az_open_ai_end_point}"

#     system_message = "You are an AI assistant that helps people find information."

#     prompt =f"""
# Return JSON:
# category, severity, summary, root_cause, recommended_actions
# Log: {message}
# """

#     # Conditional payload based on model deployment name
#     if model_deployment_name == "deploy-gpt-4o":
#         payload = json.dumps({
#             "messages": [
#                 {"role": "system", "content": system_message},
#                 {"role": "user", "content": prompt}
#             ],
#             "maxTokens": 4096,
#             "temperature": 0.2,
#             "topP": 0.95,
#             "frequencyPenalty": 0,
#             "presencePenalty": 0,
#             "stop": None
#         })
#     elif model_deployment_name == "deploy-gpt-5":
#         payload = json.dumps({
#             "messages": [
#                 {"role": "system", "content": system_message},
#                 {"role": "user", "content": prompt}
#             ],
#             "maxCompletionTokens": 16384,
#             "temperature": 1,  # GPT-5 requires temperature to be 1
#             "frequencyPenalty": 0,
#             "presencePenalty": 0,
#             "stop": None
#         })

#     # Common headers for both models
#     headers = {
#         'client_id': mule_openai_api_client_id,
#         'client_secret': mule_openai_api_client_secret,
#         'Content-Type': 'application/json'
#     }

#     # Calling the Mule API which in turn calls Azure Open AI API
#     try:
#         logger.info("? IDA AI Log Agent started")
#         response = requests.request("POST", mule_openai_api_url, headers=headers, data=payload,timeout=12)
#         #print(f"Raw Response from LLM {model_deployment_name}:\n {json.loads(response.content)['choices'][0]}")
        
#         # Extracting only the response text from the LLM
#         llm_response = json.loads(response.content)['choices'][0]['message']['content']
#         return llm_response
#     except Exception as e:
#         logger.exception(f"Exception occurred while calling Mule API - {e}")
#         return None

# # Example usage
# # user_prompt = "Invalid client id or secret"
# # gpt_result = enrich_with_gpt(user_prompt)
# # print(f"GPT Response: {gpt_result}")
import requests
import json
import time
from logger import setup_logger
logger = setup_logger()
# -----------------------------------------------------------------------------
# ? CYBERARK FUNCTIONS (INLINE - NO IMPORTS)
# -----------------------------------------------------------------------------

def get_mule_client_secret_cyberark(account_name):
    try:
        cyberark_app_id = "Azure_OpenAI_API_Dev_APP"
        reason_for_checkout = "Automated checkout to get client secret"
        cyberark_safe_name = "Azure_OpenAI_API_Dev"

        cyberark_api_url = (
            f"https://cyberark.mfs.com/AIMWebService/api/accounts"
            f"?AppID={cyberark_app_id}"
            f"&Reason={reason_for_checkout}"
            f"&Query=Safe={cyberark_safe_name};Object={account_name}"
        )

        res = requests.get(cyberark_api_url, timeout=10)
        res.raise_for_status()

        logger.info("? Retrieved Mule client secret from CyberArk")
        return res.json()["Content"]

    except Exception as e:
        print(f"? CyberArk mule secret error: {e}")
        return None


def get_aoai_key_cyberark(account_name):
    try:
        cyberark_app_id = "Azure_OpenAI_API_Dev_APP"
        reason_for_checkout = "Get AOAI API key"
        cyberark_safe_name = "Azure_OpenAI_API_Dev"

        cyberark_api_url = (
            f"https://cyberark.mfs.com/AIMWebService/api/accounts"
            f"?AppID={cyberark_app_id}"
            f"&Reason={reason_for_checkout}"
            f"&Query=Safe={cyberark_safe_name};Object={account_name}"
        )

        res = requests.get(cyberark_api_url, timeout=10)
        res.raise_for_status()

        logger.info("? Retrieved AOAI API key from CyberArk")
        return res.json()["Content"]

    except Exception as e:
        print(f"? CyberArk AOAI key error: {e}")
        return None


# -----------------------------------------------------------------------------
# ? CONFIG (ALL INLINE)
# -----------------------------------------------------------------------------

mule_openai_api_client_id = "dc-g7ap1ke6s9t60lpjtwlvppvbi"

cyberark_mule_account_name = "STAGE_MULE_AOAI_API_CLIENT_ID_dc-g7ap1ke6s9t60lpjtwlvppvbi"
cyberark_aoai_object_name = "APIKEY_mfs-ai-svcs-api-stg"

model_deployment_name = "deploy-gpt-5-4"
open_ai_model_version = "2024-12-01-preview"
is_web_search = False   # ? toggle

# ? Fetch secrets ONCE (important for performance)
mule_openai_api_client_secret = get_mule_client_secret_cyberark(cyberark_mule_account_name)
open_ai_api_key = get_aoai_key_cyberark(cyberark_aoai_object_name)


# -----------------------------------------------------------------------------
# ? URL BUILDER
# -----------------------------------------------------------------------------

def build_url():
    base = "https://apigateway-stage.mfs.com/ECP/git-aoai-sapi/v1/chat-completions"

    if is_web_search:
        return f"{base}?deploymentId={model_deployment_name}&apiKey={open_ai_api_key}&apiVersion={open_ai_model_version}&websearch=yes"
    else:
        return f"{base}?deploymentId={model_deployment_name}&apiKey={open_ai_api_key}&apiVersion={open_ai_model_version}"


# -----------------------------------------------------------------------------
# ? MAIN FUNCTION (THIS IS WHAT YOU CALL)
# -----------------------------------------------------------------------------

def enrich_with_gpt(message, retries=2):
    """
    ? Calls Mule ? Azure OpenAI
    ? Thread-safe
    ? Timeout + retry enabled
    ? Returns JSON or fallback
    """

    url = build_url()

    system_message = """
    You are a technical expert acting as an error triage and identification assistant. 
    You will be receiving raw logs from the Charles River Investment Management Solution application and analyzing them individually. 

    For each log:
    - Return a Summary of the error
    - Return your best approach to what can be the Root Cause for the issue
    - Return Recommended Actions on a list format detailing what is the best course of action to resolve the error. 
    If no resolution is recommended, return on a list format what could be the best course of action for investigation.
    """

    user_prompt = f"""
    Please process the raw logs one by one and return the response on a STRICT JSON format:
    category, severity, summary, root_cause, recommended_actions

    Log: {message}
    """

    is_gpt5_model = model_deployment_name in ["deploy-gpt-5", "deploy-gpt-5-4"]
    is_gpt4o_model = model_deployment_name == "deploy-gpt-4o"

    # ? Build payload
    if is_web_search:
        payload = {
            "prompt": user_prompt
        }

    elif is_gpt5_model:
        payload = {
            "messages": [
                {"role": "system", "content": system_message},
                {"role": "user", "content": user_prompt}
            ],
            "maxCompletionTokens": 16384,
            "temperature": 1
        }

    elif is_gpt4o_model:
        payload = {
            "messages": [
                {"role": "system", "content": system_message},
                {"role": "user", "content": user_prompt}
            ],
            "maxTokens": 4096,
            "temperature": 0.2,
            "topP": 0.95
        }

    else:
        return {"error": "unsupported model"}

    headers = {
        "client_id": mule_openai_api_client_id,
        "client_secret": mule_openai_api_client_secret,
        "Content-Type": "application/json"
    }

    # ? RETRY LOOP
    for attempt in range(retries + 1):
        try:
            logger.info("getting into azure ai")
            response = requests.post(
                url,
                headers=headers,
                json=payload,
                timeout=10   # ? prevents hanging threads
            )

            response.raise_for_status()
            response_json = response.json()

            # ? Extract response
            if is_web_search:
                message_output = next(
                    (item for item in response_json.get("output", [])
                     if item.get("type") == "message"),
                    None
                )

                if not message_output:
                    return None

                text = message_output["content"][0]["text"]

            else:
                text = response_json["choices"][0]["message"]["content"]

            # ? Parse JSON safely
            try:
                return json.loads(text)
            except:
                return {"raw_response": text}

        except requests.exceptions.Timeout:
            print(f"?? GPT timeout attempt {attempt + 1}")
            time.sleep(2)

        except Exception as e:
            print(f"? GPT error: {e}")
            return {"error": str(e)}

    return {"error": "timeout"}

