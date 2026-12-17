#!/bin/bash
# Creates the AWS messaging resources on LocalStack, mirroring the production layout:
# one SNS topic for account events and one SQS queue (with DLQ) per consumer area.
#
# Retry policy for every queue: a message that fails becomes visible again after
# 15 minutes (VisibilityTimeout) and moves to the DLQ after 5 receives (maxReceiveCount).
# In real AWS the queues also need a policy allowing the topic to send messages (provisioned via IaC).
set -euo pipefail

REGION="sa-east-1"
TOPIC_NAME="krt-account-events"
CONSUMER_AREAS=("fraud-prevention" "cards")
RETRY_INTERVAL_SECONDS=900
MAX_ATTEMPTS=5

topic_arn=$(awslocal sns create-topic --name "$TOPIC_NAME" --region "$REGION" --query TopicArn --output text)

for area in "${CONSUMER_AREAS[@]}"; do
  dlq_url=$(awslocal sqs create-queue --queue-name "$area-account-events-dlq" --region "$REGION" --query QueueUrl --output text)
  dlq_arn=$(awslocal sqs get-queue-attributes --queue-url "$dlq_url" --attribute-names QueueArn --region "$REGION" --query Attributes.QueueArn --output text)

  redrive_policy="{\\\"deadLetterTargetArn\\\":\\\"$dlq_arn\\\",\\\"maxReceiveCount\\\":\\\"$MAX_ATTEMPTS\\\"}"
  queue_url=$(awslocal sqs create-queue \
    --queue-name "$area-account-events" \
    --region "$REGION" \
    --attributes "{\"VisibilityTimeout\":\"$RETRY_INTERVAL_SECONDS\",\"RedrivePolicy\":\"$redrive_policy\"}" \
    --query QueueUrl --output text)
  queue_arn=$(awslocal sqs get-queue-attributes --queue-url "$queue_url" --attribute-names QueueArn --region "$REGION" --query Attributes.QueueArn --output text)

  awslocal sns subscribe \
    --topic-arn "$topic_arn" \
    --protocol sqs \
    --notification-endpoint "$queue_arn" \
    --attributes RawMessageDelivery=true \
    --region "$REGION" > /dev/null

  echo "Queue $area-account-events subscribed to $TOPIC_NAME (DLQ: $area-account-events-dlq)"
done
